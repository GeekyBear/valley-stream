using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace ValleyStream.Twitch;

/// <summary>Receives Twitch events over the EventSub WebSocket. Must not reference Stardew Valley or SMAPI.</summary>
internal sealed class EventSubClient
{
    private const string RedemptionType = "channel.channel_points_custom_reward_redemption.add";
    private const string CheerType = "channel.cheer";
    private const string ChatType = "channel.chat.message";
    private const string SubscribeType = "channel.subscribe";
    private const string ResubType = "channel.subscription.message";
    private const string GiftSubsType = "channel.subscription.gift";
    private const string FollowType = "channel.follow";

    /// <summary>The event types to receive, and the permission each one needs.</summary>
    private static readonly (string Type, string Scope)[] EventTypes =
    {
        (RedemptionType, TwitchAuth.RedemptionsScope),
        (CheerType, TwitchAuth.BitsScope),
        (ChatType, TwitchAuth.ChatScope),
        (SubscribeType, TwitchAuth.SubscriptionsScope),
        (ResubType, TwitchAuth.SubscriptionsScope),
        (GiftSubsType, TwitchAuth.SubscriptionsScope),
        (FollowType, TwitchAuth.FollowersScope)
    };

    private const int MaxMessageBytes = 1024 * 1024;
    private const int MaxRememberedIds = 1000;

    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan DrainTime = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan SubscribeRetryDelay = TimeSpan.FromSeconds(30);

    /// <summary>How long a connection must last before earlier failures are forgotten.</summary>
    private static readonly TimeSpan StableTime = TimeSpan.FromSeconds(30);

    private readonly HttpClient Http;
    private readonly TwitchAuth Auth;
    private readonly TwitchEndpoints Endpoints;
    private readonly Action<TwitchEvent> OnEvent;
    private readonly Action<TwitchNotice> OnNotice;
    private readonly TimeSpan KeepaliveMargin;

    private readonly HashSet<string> SeenIds = new();
    private readonly Queue<string> SeenOrder = new();

    public EventSubClient(HttpClient http, TwitchAuth auth, TwitchEndpoints endpoints, Action<TwitchEvent> onEvent, Action<TwitchNotice> onNotice, TimeSpan? keepaliveMargin = null)
    {
        this.Http = http;
        this.Auth = auth;
        this.Endpoints = endpoints;
        this.OnEvent = onEvent;
        this.OnNotice = onNotice;
        this.KeepaliveMargin = keepaliveMargin ?? TimeSpan.FromSeconds(10);
    }

    private enum SubscribeResult
    {
        Active,

        /// <summary>Twitch refused, so retrying won't help.</summary>
        Rejected,

        /// <summary>A temporary failure.</summary>
        Failed
    }

    /// <summary>Receive events until cancelled, reconnecting as needed.</summary>
    /// <exception cref="LoginRequiredException">The session is no longer valid.</exception>
    public async Task RunAsync(TwitchAccount account, CancellationToken ct)
    {
        HashSet<string> reportedTypes = new();
        int failures = 0;

        // Sessions approved before the mod asked for a permission don't have it, so skip those events until the streamer signs in again.
        string[] missingScopes = EventTypes.Select(entry => entry.Scope).Distinct().Where(scope => !HasScope(account, scope)).ToArray();
        if (missingScopes.Length > 0)
            this.OnNotice(new MissingScopesNotice(missingScopes));

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            Stopwatch connected = new();
            string reason;
            try
            {
                await this.RunConnectionAsync(account, reportedTypes, connected, ct).ConfigureAwait(false);
                reason = "connection closed";
            }
            catch (Exception ex) when (ex is not LoginRequiredException && !ct.IsCancellationRequested)
            {
                reason = ex.Message;
            }

            failures = connected.Elapsed >= StableTime ? 1 : failures + 1;
            this.OnNotice(new ConnectionLostNotice(failures, reason));
            await Task.Delay(Backoff.GetDelay(failures), ct).ConfigureAwait(false);
        }
    }

    /// <summary>Open a new session, subscribe, and receive events until the connection ends.</summary>
    private async Task RunConnectionAsync(TwitchAccount account, HashSet<string> reportedTypes, Stopwatch connected, CancellationToken ct)
    {
        using CancellationTokenSource sessionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        Connection connection = await this.ConnectAsync(this.Endpoints.WebSocket, sessionCts.Token).ConfigureAwait(false);
        Task<Connection>? replacement = null;
        Task retries = Task.CompletedTask;

        try
        {
            // Subscribe in parallel, since Twitch closes the connection if nothing is subscribed within 10 seconds.
            string[] types = EventTypes.Where(entry => HasScope(account, entry.Scope)).Select(entry => entry.Type).ToArray();
            SubscribeResult[] results = await Task.WhenAll(types.Select(type => this.SubscribeAsync(type, account, connection.SessionId, reportedTypes, sessionCts.Token))).ConfigureAwait(false);
            if (!results.Contains(SubscribeResult.Active))
                throw new InvalidOperationException("Twitch didn't accept any subscription.");

            connected.Start();
            this.OnNotice(new ConnectedNotice(account.Login));

            string[] failedTypes = types.Where((_, i) => results[i] == SubscribeResult.Failed).ToArray();
            if (failedTypes.Length > 0)
                retries = this.RetrySubscriptionsAsync(failedTypes, account, () => connection.SessionId, reportedTypes, sessionCts.Token);

            Task<string?> receive = ReceiveAsync(connection, sessionCts.Token);
            while (true)
            {
                if (replacement is not null)
                {
                    // Twitch asked us to move to a new connection; keep reading the old one until the new one is ready.
                    await Task.WhenAny(receive, replacement).ConfigureAwait(false);
                    bool oldConnectionEnded = receive.IsCompleted && (!receive.IsCompletedSuccessfully || receive.Result is null);
                    if (replacement.IsCompleted || oldConnectionEnded)
                    {
                        Connection next = await replacement.ConfigureAwait(false);
                        replacement = null;

                        Connection previous = connection;
                        connection = next;
                        using (previous)
                            await this.DrainAsync(previous, receive, sessionCts.Token).ConfigureAwait(false);

                        receive = ReceiveAsync(connection, sessionCts.Token);
                        this.OnNotice(new DiagnosticNotice("Moved to a new Twitch connection."));
                        continue;
                    }
                }

                string? message = await receive.ConfigureAwait(false);
                if (message is null)
                    throw new WebSocketException($"Twitch closed the connection (code {(int?)connection.Socket.CloseStatus}).");

                string? reconnectUrl = this.HandleMessage(message);
                if (reconnectUrl is not null && replacement is null)
                    replacement = this.ConnectAsync(new Uri(reconnectUrl), sessionCts.Token);

                receive = ReceiveAsync(connection, sessionCts.Token);
            }
        }
        finally
        {
            sessionCts.Cancel();
            connection.Dispose();
            await retries.ConfigureAwait(false);

            if (replacement is not null)
            {
                try
                {
                    (await replacement.ConfigureAwait(false)).Dispose();
                }
                catch
                {
                    // the connection is being abandoned anyway
                }
            }
        }
    }

    /// <summary>Connect and wait for the welcome message.</summary>
    private async Task<Connection> ConnectAsync(Uri url, CancellationToken ct)
    {
        Connection connection = new(ConnectTimeout);
        try
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(ConnectTimeout);
            await connection.Socket.ConnectAsync(url, timeout.Token).ConfigureAwait(false);

            string message = await ReceiveAsync(connection, ct).ConfigureAwait(false)
                ?? throw new WebSocketException("Twitch closed the connection before the welcome message.");
            using JsonDocument json = JsonDocument.Parse(message);
            if (json.RootElement.GetProperty("metadata").GetRequiredString("message_type") != "session_welcome")
                throw new WebSocketException("Twitch didn't send a welcome message.");

            JsonElement session = json.RootElement.GetProperty("payload").GetProperty("session");
            connection.SessionId = session.GetRequiredString("id");
            JsonElement keepalive = session.GetProperty("keepalive_timeout_seconds");
            connection.ReceiveTimeout = TimeSpan.FromSeconds(keepalive.ValueKind == JsonValueKind.Number ? keepalive.GetInt32() : 30) + this.KeepaliveMargin;
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>Handle events still in transit on a connection that's being replaced.</summary>
    private async Task DrainAsync(Connection connection, Task<string?> receive, CancellationToken ct)
    {
        Task timeout = Task.Delay(DrainTime, ct);
        try
        {
            while (await Task.WhenAny(receive, timeout).ConfigureAwait(false) == receive)
            {
                string? message = await receive.ConfigureAwait(false);
                if (message is null)
                    return;

                this.HandleMessage(message);
                receive = ReceiveAsync(connection, ct);
            }

            // Disposing the connection ends this read; observe its error so it isn't reported as unhandled.
            _ = receive.ContinueWith(task => _ = task.Exception, TaskContinuationOptions.OnlyOnFaulted);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // the old connection is already gone
        }
    }

    /// <summary>Receive a text message, or <c>null</c> if the connection was closed.</summary>
    private static async Task<string?> ReceiveAsync(Connection connection, CancellationToken ct)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(connection.ReceiveTimeout);

        try
        {
            using MemoryStream message = new();
            byte[] buffer = new byte[8192];
            while (true)
            {
                WebSocketReceiveResult result = await connection.Socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                    return null;

                message.Write(buffer, 0, result.Count);
                if (message.Length > MaxMessageBytes)
                    throw new WebSocketException("Twitch sent a message that's too large.");
                if (result.EndOfMessage)
                    return Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException("Twitch stopped sending messages.");
        }
    }

    /// <summary>Handle a message from Twitch. Invalid messages are ignored.</summary>
    /// <returns>The URL to move to, if Twitch asked for that.</returns>
    private string? HandleMessage(string message)
    {
        try
        {
            using JsonDocument json = JsonDocument.Parse(message);
            JsonElement metadata = json.RootElement.GetProperty("metadata");
            JsonElement payload = json.RootElement.GetProperty("payload");

            switch (metadata.GetRequiredString("message_type"))
            {
                case "notification":
                    if (this.TryRemember(metadata.GetRequiredString("message_id")) && ParseEvent(metadata, payload.GetProperty("event")) is { } twitchEvent)
                        this.OnEvent(twitchEvent);
                    break;

                case "session_reconnect":
                    return payload.GetProperty("session").GetRequiredString("reconnect_url");

                case "revocation":
                    JsonElement subscription = payload.GetProperty("subscription");
                    this.OnNotice(new SubscriptionUnavailableNotice(subscription.GetRequiredString("type"), subscription.GetRequiredString("status")));
                    break;
            }
        }
        catch (Exception ex) when (JsonExtensions.IsFormatError(ex))
        {
            this.OnNotice(new DiagnosticNotice($"Ignored an invalid Twitch message: {ex.Message}"));
        }

        return null;
    }

    private static TwitchEvent? ParseEvent(JsonElement metadata, JsonElement data)
    {
        string id = metadata.GetRequiredString("message_id");
        DateTimeOffset timestamp = metadata.GetProperty("message_timestamp").GetDateTimeOffset();

        switch (metadata.GetRequiredString("subscription_type"))
        {
            case RedemptionType:
                JsonElement reward = data.GetProperty("reward");
                return new RewardRedeemedEvent(
                    id,
                    ParseUser(data, "user"),
                    timestamp,
                    reward.GetRequiredString("id"),
                    reward.GetRequiredString("title"),
                    reward.GetProperty("cost").GetInt32(),
                    data.GetProperty("user_input").GetString() ?? ""
                );

            case CheerType:
                TwitchUser? user = data.GetProperty("is_anonymous").GetBoolean() ? null : ParseUser(data, "user");
                return new CheerEvent(id, user, timestamp, data.GetProperty("bits").GetInt32(), data.GetRequiredString("message"));

            case SubscribeType:
                return new SubscriptionEvent(id, ParseUser(data, "user"), timestamp, data.GetRequiredString("tier"), data.GetProperty("is_gift").GetBoolean());

            case ResubType:
                return new ResubEvent(id, ParseUser(data, "user"), timestamp, data.GetRequiredString("tier"), data.GetProperty("cumulative_months").GetInt32());

            case GiftSubsType:
                TwitchUser? gifter = data.GetProperty("is_anonymous").GetBoolean() ? null : ParseUser(data, "user");
                return new GiftSubsEvent(id, gifter, timestamp, data.GetRequiredString("tier"), data.GetProperty("total").GetInt32());

            case FollowType:
                return new FollowEvent(id, ParseUser(data, "user"), timestamp);

            case ChatType:
                // In a shared chat, ignore messages sent in the other channels.
                if (data.TryGetProperty("source_broadcaster_user_id", out JsonElement source) && source.GetString() is { } sourceId && sourceId != data.GetRequiredString("broadcaster_user_id"))
                    return null;

                return new ChatMessageEvent(id, ParseUser(data, "chatter_user"), timestamp, data.GetProperty("message").GetRequiredString("text"));

            default:
                return null;
        }
    }

    /// <summary>Whether the streamer approved a permission. If Twitch didn't list the permissions, assume they did.</summary>
    private static bool HasScope(TwitchAccount account, string scope)
    {
        return account.Scopes.Count == 0 || account.Scopes.Contains(scope);
    }

    private static TwitchUser ParseUser(JsonElement data, string prefix)
    {
        return new TwitchUser(data.GetRequiredString($"{prefix}_login"), data.GetRequiredString($"{prefix}_name"));
    }

    /// <summary>Track a message ID, returning <c>false</c> if it was already received.</summary>
    private bool TryRemember(string id)
    {
        if (!this.SeenIds.Add(id))
            return false;

        this.SeenOrder.Enqueue(id);
        if (this.SeenOrder.Count > MaxRememberedIds)
            this.SeenIds.Remove(this.SeenOrder.Dequeue());
        return true;
    }

    /// <summary>Keep retrying subscriptions that failed temporarily, while the others work normally.</summary>
    private async Task RetrySubscriptionsAsync(string[] types, TwitchAccount account, Func<string> getSessionId, HashSet<string> reportedTypes, CancellationToken ct)
    {
        try
        {
            List<string> pending = new(types);
            while (pending.Count > 0)
            {
                await Task.Delay(SubscribeRetryDelay, ct).ConfigureAwait(false);
                foreach (string type in pending.ToArray())
                {
                    if (await this.SubscribeAsync(type, account, getSessionId(), reportedTypes, ct).ConfigureAwait(false) != SubscribeResult.Failed)
                        pending.Remove(type);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // the session ended
        }
        catch (LoginRequiredException)
        {
            // the hourly validation reports this
        }
    }

    /// <summary>Subscribe to an event type. Only an invalid session or cancellation throws an exception.</summary>
    private async Task<SubscribeResult> SubscribeAsync(string type, TwitchAccount account, string sessionId, HashSet<string> reportedTypes, CancellationToken ct)
    {
        try
        {
            string token = this.Auth.AccessToken;
            HttpResponseMessage response = await this.PostSubscriptionAsync(type, account, sessionId, token, ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                response.Dispose();
                token = await this.Auth.RefreshAsync(token, ct).ConfigureAwait(false);
                response = await this.PostSubscriptionAsync(type, account, sessionId, token, ct).ConfigureAwait(false);
            }

            using (response)
            {
                // a conflict means the subscription already exists
                if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.Conflict)
                    return SubscribeResult.Active;

                string reason = $"{(int)response.StatusCode}: {await TwitchAuth.ReadErrorAsync(response, ct).ConfigureAwait(false)}";
                if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                {
                    bool isNew;
                    lock (reportedTypes)
                        isNew = reportedTypes.Add(type);
                    if (isNew)
                        this.OnNotice(new SubscriptionUnavailableNotice(type, reason));
                    return SubscribeResult.Rejected;
                }

                this.OnNotice(new DiagnosticNotice($"Couldn't subscribe to {type}, will retry: {reason}"));
                return SubscribeResult.Failed;
            }
        }
        catch (Exception ex) when (ex is not LoginRequiredException && !ct.IsCancellationRequested)
        {
            this.OnNotice(new DiagnosticNotice($"Couldn't subscribe to {type}, will retry: {ex.Message}"));
            return SubscribeResult.Failed;
        }
    }

    private async Task<HttpResponseMessage> PostSubscriptionAsync(string type, TwitchAccount account, string sessionId, string token, CancellationToken ct)
    {
        Dictionary<string, string> condition = new() { ["broadcaster_user_id"] = account.UserId };
        if (type == ChatType)
            condition["user_id"] = account.UserId;
        if (type == FollowType)
            condition["moderator_user_id"] = account.UserId;

        string body = JsonSerializer.Serialize(new
        {
            type,
            version = type == FollowType ? "2" : "1",
            condition,
            transport = new { method = "websocket", session_id = sessionId }
        });

        using HttpRequestMessage request = new(HttpMethod.Post, this.Endpoints.Subscriptions);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("Client-Id", this.Auth.ClientId);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return await this.Http.SendAsync(request, ct).ConfigureAwait(false);
    }

    /// <summary>An open WebSocket and its session info.</summary>
    private sealed class Connection : IDisposable
    {
        public Connection(TimeSpan receiveTimeout)
        {
            this.ReceiveTimeout = receiveTimeout;

            // Twitch closes the connection if the client sends anything except replies to its pings.
            this.Socket.Options.KeepAliveInterval = TimeSpan.Zero;
        }

        public ClientWebSocket Socket { get; } = new();
        public string SessionId { get; set; } = "";
        public TimeSpan ReceiveTimeout { get; set; }

        public void Dispose() => this.Socket.Dispose();
    }
}
