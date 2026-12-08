namespace ValleyStream.Twitch;

/// <summary>Manages signing in and receiving events. Callbacks run on background threads.</summary>
internal sealed class TwitchService
{
    private static readonly TimeSpan ValidationInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan ValidationRetryDelay = TimeSpan.FromMinutes(1);

    private readonly TwitchAuth Auth;
    private readonly EventSubClient EventSub;
    private readonly Action<TwitchNotice> OnNotice;

    private readonly object StateLock = new();
    private CancellationTokenSource LoginCts = new();
    private CancellationTokenSource SessionCts = new();
    private Task SessionTask = Task.CompletedTask;

    public TwitchService(string clientId, TwitchEndpoints endpoints, ITokenStore store, Action<TwitchEvent> onEvent, Action<TwitchNotice> onNotice, TimeSpan? keepaliveMargin = null)
    {
        HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };
        this.OnNotice = onNotice;
        this.Auth = new TwitchAuth(http, clientId, endpoints, store, onNotice);
        this.EventSub = new EventSubClient(http, this.Auth, endpoints, onEvent, onNotice, keepaliveMargin);
    }

    /// <summary>Connect with the saved session, if there is one.</summary>
    public void Start()
    {
        try
        {
            if (this.Auth.TryLoadSession())
                this.StartSession();
        }
        catch (Exception ex)
        {
            this.OnNotice(new DiagnosticNotice($"Couldn't read the saved Twitch session: {ex.GetType().Name}"));
            this.OnNotice(new LoginRequiredNotice());
        }
    }

    /// <summary>Start signing in, replacing any earlier attempt. The current session keeps working until the new one is approved.</summary>
    public void BeginLogin()
    {
        CancellationToken ct;
        lock (this.StateLock)
        {
            this.LoginCts.Cancel();
            this.LoginCts = new CancellationTokenSource();
            ct = this.LoginCts.Token;
        }

        _ = Task.Run(() => this.LoginAsync(ct));
    }

    private async Task LoginAsync(CancellationToken ct)
    {
        try
        {
            DeviceLogin login = await this.Auth.RequestLoginAsync(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            this.OnNotice(new LoginCodeNotice(login.UserCode, login.VerificationUri));

            TwitchTokens tokens = await this.Auth.WaitForApprovalAsync(login, ct).ConfigureAwait(false);
            lock (this.StateLock)
                this.SessionCts.Cancel();
            await this.Auth.SetSessionAsync(tokens).ConfigureAwait(false);
            this.StartSession();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // replaced by a newer attempt
        }
        catch (Exception ex)
        {
            this.OnNotice(new LoginFailedNotice(ex.Message, ex is LoginFailedException { IsExpired: true }));
        }
    }

    private void StartSession()
    {
        lock (this.StateLock)
        {
            this.SessionCts.Cancel();
            this.SessionCts = new CancellationTokenSource();

            CancellationToken ct = this.SessionCts.Token;
            Task previous = this.SessionTask;
            this.SessionTask = Task.Run(() => this.RunSessionAsync(previous, ct));
        }
    }

    /// <summary>Receive events until the session is replaced or becomes invalid. Never throws an exception.</summary>
    private async Task RunSessionAsync(Task previous, CancellationToken ct)
    {
        await previous.ConfigureAwait(false);

        try
        {
            TwitchAccount account = await this.ValidateWithRetryAsync(ct).ConfigureAwait(false);

            using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            Task events = this.EventSub.RunAsync(account, cts.Token);
            Task validation = this.ValidateHourlyAsync(cts.Token);

            // Both run until something fails, so stop the other one and report the original error.
            Task ended = await Task.WhenAny(events, validation).ConfigureAwait(false);
            cts.Cancel();
            try
            {
                await Task.WhenAll(events, validation).ConfigureAwait(false);
            }
            catch
            {
                // handled below
            }
            await ended.ConfigureAwait(false);
        }
        catch (Exception) when (ct.IsCancellationRequested)
        {
            // replaced by a newer session
        }
        catch (LoginRequiredException)
        {
            this.OnNotice(new LoginRequiredNotice());
        }
        catch (Exception ex)
        {
            this.OnNotice(new DiagnosticNotice($"The Twitch session stopped unexpectedly: {ex}"));
            this.OnNotice(new LoginRequiredNotice());
        }
    }

    /// <summary>Validate the session, retrying for as long as Twitch can't be reached.</summary>
    private async Task<TwitchAccount> ValidateWithRetryAsync(CancellationToken ct)
    {
        for (int failures = 1; ; failures++)
        {
            try
            {
                return await this.Auth.ValidateAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not LoginRequiredException && !ct.IsCancellationRequested)
            {
                this.OnNotice(new ConnectionLostNotice(failures, ex.Message));
            }

            await Task.Delay(Backoff.GetDelay(failures), ct).ConfigureAwait(false);
        }
    }

    private async Task ValidateHourlyAsync(CancellationToken ct)
    {
        TimeSpan delay = ValidationInterval;
        while (true)
        {
            await Task.Delay(delay, ct).ConfigureAwait(false);
            try
            {
                await this.Auth.ValidateAsync(ct).ConfigureAwait(false);
                delay = ValidationInterval;
            }
            catch (Exception ex) when (ex is not LoginRequiredException && !ct.IsCancellationRequested)
            {
                this.OnNotice(new DiagnosticNotice($"Couldn't validate the Twitch session, will retry: {ex.Message}"));
                delay = ValidationRetryDelay;
            }
        }
    }
}
