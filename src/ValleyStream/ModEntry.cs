using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using ValleyStream.Config;
using ValleyStream.Core;
using ValleyStream.Features;
using ValleyStream.Persistence;
using ValleyStream.Twitch;

namespace ValleyStream;

/// <summary>The SMAPI entry point, which wires everything together.</summary>
internal sealed class ModEntry : Mod
{
    /// <summary>The Twitch application ID. This is public by design, since the mod is a public client without a secret.</summary>
    private const string TwitchClientId = "y5if9fub3rilzli6f92pf93s8v8d5m";

    /// <summary>How many connection attempts must fail in a row before warning the streamer.</summary>
    private const int FailuresBeforeWarning = 3;

    /// <summary>The Twitch events received by background threads.</summary>
    private readonly EventQueue<TwitchEvent> Events = new();

    /// <summary>The Twitch connection changes received by background threads.</summary>
    private readonly EventQueue<TwitchNotice> Notices = new();

    // set in Entry
    private TwitchService Twitch = null!;
    private RequestRouter Router = null!;
    private PendingRequests Requests = null!;
    private ViewerMail ViewerMail = null!;
    private AnimalNaming AnimalNaming = null!;
    private ChatGifts ChatGifts = null!;
    private ChatPolls ChatPolls = null!;
    private JunimoVisits JunimoVisits = null!;

    /// <summary>Whether to show the next connection in the game. Automatic reconnections are only logged.</summary>
    private bool AnnounceConnection;

    /// <inheritdoc />
    public override void Entry(IModHelper helper)
    {
        ModConfig config = helper.ReadConfig<ModConfig>();
        config.Normalize();

        WordFilter filter = new(config.BlockedWords);
        ModDataStore store = new(helper.Data, this.Monitor, Path.Combine(Constants.DataPath, ".smapi", "mod-data", this.ModManifest.UniqueID.ToLower()));
        FeatureContext context = new(helper, this.Monitor, this.ModManifest.UniqueID, filter, store, this.ShowHudMessage);

        this.Router = new RequestRouter(config);
        this.Requests = new PendingRequests(store);
        this.ViewerMail = new ViewerMail(context, config);
        this.ViewerMail.Register();
        this.AnimalNaming = new AnimalNaming(context, config);
        this.AnimalNaming.Register();
        this.ChatGifts = new ChatGifts(context, config, this.ViewerMail);
        this.ChatPolls = new ChatPolls(context, config);
        this.ChatPolls.Register();
        this.JunimoVisits = new JunimoVisits(context, config);
        this.JunimoVisits.Register();
        new ReviewPanel(context, config, () => this.ViewerMail.GetWaiting().Concat(this.AnimalNaming.GetWaiting())).Register();
        new JunimoAlbum(context, () => this.JunimoVisits.Album).Register();
        new TestCommands(context, config, this.Events.Enqueue).Register();

        this.Twitch = new TwitchService(TwitchClientId, TwitchEndpoints.Production, new TokenStore(helper.Data), this.Events.Enqueue, this.Notices.Enqueue);

        helper.Events.GameLoop.GameLaunched += (_, _) =>
        {
            new ConfigMenu(helper, this.ModManifest, config, onSaved: () => filter.SetBlockedWords(config.BlockedWords)).Register();
            this.Requests.Load();
            this.Twitch.Start();
        };
        helper.Events.GameLoop.SaveLoaded += this.OnSaveLoaded;
        helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;

        helper.ConsoleCommands.Add("vs_hello", helper.Translation.Get("command.hello.description"), this.OnHelloCommand);
        helper.ConsoleCommands.Add("vs_login", helper.Translation.Get("command.login.description"), this.OnLoginCommand);

        this.Monitor.Log(helper.Translation.Get("mod.loaded"), LogLevel.Info);
    }

    /// <summary>Tell players who joined someone else's game that the features are disabled.</summary>
    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
    {
        if (Context.IsOnHostComputer)
            return;

        this.Monitor.Log(this.Helper.Translation.Get("multiplayer.host-only"), LogLevel.Warn);
        this.ShowHudMessage(this.Helper.Translation.Get("multiplayer.host-only.hud"));
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        // in split-screen mode, this is called for each player
        if (Context.ScreenId != 0)
            return;

        while (this.Notices.TryDequeue(out TwitchNotice? notice))
            this.HandleNotice(notice);

        // This doesn't change the save, so it doesn't need a safe state.
        while (this.Events.TryDequeue(out TwitchEvent? twitchEvent))
            this.ReceiveEvent(twitchEvent);

        if (SafeStateGate.IsSafe())
            this.Requests.ApplyNext(this.ApplyRequest);
    }

    /// <summary>Count a vote, or save what the viewer asked for until it can be applied.</summary>
    private void ReceiveEvent(TwitchEvent twitchEvent)
    {
        this.LogTwitchEvent(twitchEvent);

        if (twitchEvent is ChatMessageEvent chat)
        {
            this.ChatPolls.HandleChat(chat);
            this.JunimoVisits.HandleChat(chat);
        }

        bool isPlaying = Context.IsWorldReady && Context.IsMainPlayer;
        if (this.Router.Route(twitchEvent, acceptCommands: isPlaying, DateTimeOffset.UtcNow) is { } request)
            this.Requests.Add(request);
    }

    private void ApplyRequest(ViewerRequest request)
    {
        switch (request.Kind)
        {
            case RequestKind.Letter:
                this.ViewerMail.SendLetter(request);
                break;

            case RequestKind.AnimalName:
                this.AnimalNaming.QueueName(request);
                break;

            case RequestKind.Gift:
                this.ChatGifts.SendGift(request);
                break;

            case RequestKind.JunimoVisit:
                this.JunimoVisits.QueueVisit(request);
                break;
        }
    }

    /// <summary>Handles the <c>vs_hello</c> console command.</summary>
    private void OnHelloCommand(string command, string[] args)
    {
        if (!Context.IsWorldReady)
        {
            this.Monitor.Log(this.Helper.Translation.Get("command.save-required"), LogLevel.Info);
            return;
        }

        this.ShowHudMessage(this.Helper.Translation.Get("command.hello.hud"));
    }

    /// <summary>Handles the <c>vs_login</c> console command.</summary>
    private void OnLoginCommand(string command, string[] args)
    {
        this.Monitor.Log(this.Helper.Translation.Get("twitch.login-started"), LogLevel.Info);
        this.AnnounceConnection = true;
        this.Twitch.BeginLogin();
    }

    private void LogTwitchEvent(TwitchEvent twitchEvent)
    {
        string user = twitchEvent.User?.DisplayName ?? this.Helper.Translation.Get("twitch.anonymous");
        string message = twitchEvent switch
        {
            RewardRedeemedEvent redeemed => $"[redeem] {user}: {redeemed.RewardTitle} ({redeemed.Cost}) {redeemed.UserInput}",
            CheerEvent cheer => $"[cheer] {user}: {cheer.Bits} bits. {cheer.Message}",
            ChatMessageEvent chat => $"[chat] {user}: {chat.Text}",
            SubscriptionEvent sub => $"[sub] {user}: tier {sub.Tier}{(sub.IsGift ? ", gifted" : "")}",
            ResubEvent resub => $"[resub] {user}: tier {resub.Tier}, {resub.CumulativeMonths} months",
            GiftSubsEvent gift => $"[gift subs] {user}: {gift.Total} tier {gift.Tier}",
            FollowEvent => $"[follow] {user}",
            _ => $"[{twitchEvent.GetType().Name}] {user}"
        };
        this.Monitor.Log(message, twitchEvent is ChatMessageEvent ? LogLevel.Trace : LogLevel.Debug);
    }

    private void HandleNotice(TwitchNotice notice)
    {
        ITranslationHelper i18n = this.Helper.Translation;
        switch (notice)
        {
            case LoginCodeNotice login:
                this.Monitor.Log(i18n.Get("twitch.login-code", new { code = login.UserCode, url = login.VerificationUri }), LogLevel.Alert);

                // Don't show the code in the game, since a viewer could use it to connect their own account.
                this.ShowHudMessage(i18n.Get("twitch.login-code.hud"));
                break;

            case LoginFailedNotice failed:
                this.Monitor.Log(failed.IsExpired ? i18n.Get("twitch.login-expired") : i18n.Get("twitch.login-failed", new { reason = failed.Reason }), LogLevel.Error);
                this.ShowHudMessage(i18n.Get("twitch.login-failed.hud"));
                break;

            case LoginRequiredNotice:
                this.Monitor.Log(i18n.Get("twitch.login-required"), LogLevel.Warn);
                this.ShowHudMessage(i18n.Get("twitch.login-required.hud"));
                break;

            case ConnectedNotice connected:
                string text = i18n.Get("twitch.connected", new { login = connected.Login });
                this.Monitor.Log(text, LogLevel.Info);
                if (this.AnnounceConnection)
                    this.ShowHudMessage(text);
                this.AnnounceConnection = false;
                break;

            case ConnectionLostNotice lost:
                this.Monitor.Log($"Twitch connection failed (attempt {lost.Attempt}): {lost.Reason}", LogLevel.Trace);
                if (lost.Attempt == FailuresBeforeWarning)
                    this.Monitor.Log(i18n.Get("twitch.connection-lost"), LogLevel.Warn);
                break;

            case SubscriptionUnavailableNotice unavailable:
                this.Monitor.Log(i18n.Get("twitch.subscription-unavailable", new { type = unavailable.Type, reason = unavailable.Reason }), LogLevel.Warn);
                break;

            case MissingScopesNotice missing:
                this.Monitor.Log(i18n.Get("twitch.missing-scopes", new { scopes = string.Join(", ", missing.Scopes) }), LogLevel.Warn);
                this.ShowHudMessage(i18n.Get("twitch.missing-scopes.hud"));
                break;

            case DiagnosticNotice diagnostic:
                this.Monitor.Log(diagnostic.Message, LogLevel.Trace);
                break;
        }
    }

    /// <summary>Show a message in the game, if a save is loaded.</summary>
    private void ShowHudMessage(string text)
    {
        if (!Context.IsWorldReady)
            return;

        Game1.addHUDMessage(new HUDMessage(GameFont.RemoveMissing(text, Game1.smallFont), HUDMessage.newQuest_type));
    }
}
