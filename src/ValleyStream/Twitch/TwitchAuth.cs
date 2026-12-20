using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ValleyStream.Twitch;

/// <summary>The signed-in Twitch account.</summary>
/// <param name="UserId">The account ID.</param>
/// <param name="Login">The account name.</param>
/// <param name="Scopes">The permissions the streamer approved.</param>
internal sealed record TwitchAccount(string UserId, string Login, IReadOnlySet<string> Scopes);

/// <summary>A pending sign-in. Only <see cref="UserCode"/> and <see cref="VerificationUri"/> may be shown.</summary>
internal sealed class DeviceLogin
{
    public string DeviceCode { get; init; } = "";
    public string UserCode { get; init; } = "";
    public string VerificationUri { get; init; } = "";
    public TimeSpan Interval { get; init; }
    public TimeSpan Lifetime { get; init; }
}

/// <summary>Twitch rejected the session, so the streamer must sign in again.</summary>
internal sealed class LoginRequiredException : Exception
{
    public LoginRequiredException()
        : base("The Twitch session is no longer valid.") { }
}

/// <summary>The sign-in attempt can't succeed anymore.</summary>
internal sealed class LoginFailedException : Exception
{
    public LoginFailedException(string message, bool isExpired = false)
        : base(message)
    {
        this.IsExpired = isExpired;
    }

    public bool IsExpired { get; }
}

/// <summary>Signs in to Twitch as a public client. Must not reference Stardew Valley or SMAPI.</summary>
internal sealed class TwitchAuth
{
    public const string RedemptionsScope = "channel:read:redemptions";
    public const string BitsScope = "bits:read";
    public const string ChatScope = "user:read:chat";
    public const string SubscriptionsScope = "channel:read:subscriptions";
    public const string FollowersScope = "moderator:read:followers";

    private const string Scopes = $"{RedemptionsScope} {BitsScope} {ChatScope} {SubscriptionsScope} {FollowersScope}";

    private readonly HttpClient Http;
    private readonly TwitchEndpoints Endpoints;
    private readonly ITokenStore Store;
    private readonly Action<TwitchNotice> OnNotice;

    /// <summary>Prevents concurrent token changes, since each refresh token only works once.</summary>
    private readonly SemaphoreSlim TokenLock = new(1, 1);
    private volatile TwitchTokens? Tokens;

    public TwitchAuth(HttpClient http, string clientId, TwitchEndpoints endpoints, ITokenStore store, Action<TwitchNotice> onNotice)
    {
        this.Http = http;
        this.ClientId = clientId;
        this.Endpoints = endpoints;
        this.Store = store;
        this.OnNotice = onNotice;
    }

    public string ClientId { get; }

    /// <summary>The current access token.</summary>
    /// <exception cref="LoginRequiredException">There's no session.</exception>
    public string AccessToken => this.Tokens?.AccessToken ?? throw new LoginRequiredException();

    /// <summary>Load the saved session, if any.</summary>
    public bool TryLoadSession()
    {
        TwitchTokens? tokens = this.Store.Load();
        if (string.IsNullOrEmpty(tokens?.AccessToken) || string.IsNullOrEmpty(tokens.RefreshToken))
            return false;

        this.Tokens = tokens;
        return true;
    }

    /// <summary>Start a sign-in which the streamer completes in a browser.</summary>
    public async Task<DeviceLogin> RequestLoginAsync(CancellationToken ct)
    {
        using HttpResponseMessage response = await this.PostAsync("device", ct, ("client_id", this.ClientId), ("scopes", Scopes)).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        using JsonDocument json = await ReadJsonAsync(response, ct).ConfigureAwait(false);
        JsonElement root = json.RootElement;
        return new DeviceLogin
        {
            DeviceCode = root.GetRequiredString("device_code"),
            UserCode = root.GetRequiredString("user_code"),
            VerificationUri = root.GetRequiredString("verification_uri"),
            Interval = TimeSpan.FromSeconds(Math.Max(1, root.GetProperty("interval").GetInt32())),
            Lifetime = TimeSpan.FromSeconds(root.GetProperty("expires_in").GetInt32())
        };
    }

    /// <summary>Wait until the streamer approves the sign-in. This doesn't replace the current session.</summary>
    /// <exception cref="LoginFailedException">The code expired or was rejected.</exception>
    public async Task<TwitchTokens> WaitForApprovalAsync(DeviceLogin login, CancellationToken ct)
    {
        TimeSpan interval = login.Interval;
        DateTime deadline = DateTime.UtcNow + login.Lifetime;

        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(interval, ct).ConfigureAwait(false);

            try
            {
                using HttpResponseMessage response = await this.PostAsync(
                    "token",
                    ct,
                    ("client_id", this.ClientId),
                    ("scopes", Scopes),
                    ("device_code", login.DeviceCode),
                    ("grant_type", "urn:ietf:params:oauth:grant-type:device_code")
                ).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                    return await ReadTokensAsync(response, ct).ConfigureAwait(false);

                if ((int)response.StatusCode is >= 400 and < 500 and not 429)
                {
                    string message = await ReadErrorAsync(response, ct).ConfigureAwait(false);
                    if (message.Equals("slow_down", StringComparison.OrdinalIgnoreCase))
                        interval += TimeSpan.FromSeconds(5);
                    else if (!message.Equals("authorization_pending", StringComparison.OrdinalIgnoreCase))
                        throw new LoginFailedException(message);
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                this.OnNotice(new DiagnosticNotice($"Couldn't check the Twitch sign-in, will retry: {ex.Message}"));
            }
        }

        throw new LoginFailedException("the code expired", isExpired: true);
    }

    /// <summary>Replace the current session.</summary>
    public async Task SetSessionAsync(TwitchTokens tokens)
    {
        await this.TokenLock.WaitAsync().ConfigureAwait(false);
        try
        {
            this.SaveTokens(tokens);
        }
        finally
        {
            this.TokenLock.Release();
        }
    }

    /// <summary>Check the session with Twitch, refreshing it if needed. Twitch requires this on startup and then hourly.</summary>
    /// <exception cref="LoginRequiredException">The session can't be recovered.</exception>
    public async Task<TwitchAccount> ValidateAsync(CancellationToken ct)
    {
        string accessToken = this.AccessToken;
        TwitchAccount? account = await this.TryValidateAsync(accessToken, ct).ConfigureAwait(false);
        if (account is null)
        {
            accessToken = await this.RefreshAsync(accessToken, ct).ConfigureAwait(false);
            account = await this.TryValidateAsync(accessToken, ct).ConfigureAwait(false);
        }

        return account ?? throw new LoginRequiredException();
    }

    /// <summary>Get a new access token after Twitch rejected one.</summary>
    /// <param name="rejectedToken">The rejected access token. If it was already replaced, the current one is returned.</param>
    /// <param name="ct">Cancels waiting for another refresh, but never a refresh in progress.</param>
    /// <exception cref="LoginRequiredException">Twitch rejected the refresh token.</exception>
    public async Task<string> RefreshAsync(string rejectedToken, CancellationToken ct)
    {
        await this.TokenLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            TwitchTokens current = this.Tokens ?? throw new LoginRequiredException();
            if (current.AccessToken != rejectedToken)
                return current.AccessToken;

            // The refresh token is spent once Twitch receives it, so don't cancel before saving the new one.
            using HttpResponseMessage response = await this.PostAsync(
                "token",
                CancellationToken.None,
                ("client_id", this.ClientId),
                ("grant_type", "refresh_token"),
                ("refresh_token", current.RefreshToken)
            ).ConfigureAwait(false);

            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
            {
                this.Tokens = null;
                this.TryStore(() => this.Store.Clear());
                throw new LoginRequiredException();
            }
            response.EnsureSuccessStatusCode();

            TwitchTokens tokens = await ReadTokensAsync(response, CancellationToken.None).ConfigureAwait(false);
            this.SaveTokens(tokens);
            return tokens.AccessToken;
        }
        finally
        {
            this.TokenLock.Release();
        }
    }

    /// <summary>Get the message from a Twitch error response.</summary>
    internal static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            using JsonDocument json = await ReadJsonAsync(response, ct).ConfigureAwait(false);
            return json.RootElement.GetRequiredString("message");
        }
        catch (Exception ex) when (JsonExtensions.IsFormatError(ex))
        {
            return $"HTTP {(int)response.StatusCode}";
        }
    }

    private void SaveTokens(TwitchTokens tokens)
    {
        this.Tokens = tokens;
        this.TryStore(() => this.Store.Save(tokens));
    }

    /// <summary>Update the saved session. If that fails, the session still works until the game closes.</summary>
    private void TryStore(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            this.OnNotice(new DiagnosticNotice($"Couldn't update the saved Twitch session: {ex.GetType().Name}"));
        }
    }

    /// <summary>Get the account for a token, or <c>null</c> if the token is invalid.</summary>
    private async Task<TwitchAccount?> TryValidateAsync(string accessToken, CancellationToken ct)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, $"{this.Endpoints.Auth}/validate");
        request.Headers.Authorization = new AuthenticationHeaderValue("OAuth", accessToken);

        using HttpResponseMessage response = await this.Http.SendAsync(request, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return null;
        response.EnsureSuccessStatusCode();

        using JsonDocument json = await ReadJsonAsync(response, ct).ConfigureAwait(false);
        HashSet<string> scopes = new();
        if (json.RootElement.TryGetProperty("scopes", out JsonElement scopeList) && scopeList.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement scope in scopeList.EnumerateArray())
            {
                if (scope.GetString() is { } name)
                    scopes.Add(name);
            }
        }

        return new TwitchAccount(json.RootElement.GetRequiredString("user_id"), json.RootElement.GetRequiredString("login"), scopes);
    }

    private async Task<HttpResponseMessage> PostAsync(string path, CancellationToken ct, params (string Key, string Value)[] fields)
    {
        using FormUrlEncodedContent content = new(fields.Select(field => new KeyValuePair<string, string>(field.Key, field.Value)));
        return await this.Http.PostAsync($"{this.Endpoints.Auth}/{path}", content, ct).ConfigureAwait(false);
    }

    private static async Task<TwitchTokens> ReadTokensAsync(HttpResponseMessage response, CancellationToken ct)
    {
        using JsonDocument json = await ReadJsonAsync(response, ct).ConfigureAwait(false);
        return new TwitchTokens
        {
            AccessToken = json.RootElement.GetRequiredString("access_token"),
            RefreshToken = json.RootElement.GetRequiredString("refresh_token")
        };
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response, CancellationToken ct)
    {
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
    }
}
