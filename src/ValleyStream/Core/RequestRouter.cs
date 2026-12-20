using ValleyStream.Config;
using ValleyStream.Twitch;

namespace ValleyStream.Core;

/// <summary>Converts Twitch events into viewer requests, based on the streamer's options.</summary>
internal sealed class RequestRouter
{
    private readonly ModConfig Config;
    private readonly CommandCooldown Cooldown = new();

    public RequestRouter(ModConfig config)
    {
        this.Config = config;
    }

    /// <summary>Get what the viewer asked for, or <c>null</c> if the event isn't a request or its feature is disabled.</summary>
    /// <param name="twitchEvent">The Twitch event.</param>
    /// <param name="acceptCommands">Whether free requests, like chat commands and follows, can be used now.</param>
    /// <param name="now">The current time.</param>
    public ViewerRequest? Route(TwitchEvent twitchEvent, bool acceptCommands, DateTimeOffset now)
    {
        switch (twitchEvent)
        {
            case RewardRedeemedEvent redeemed:
                if (this.Config.ViewerMail.Enabled && redeemed.IsReward(this.Config.ViewerMail.RewardName))
                    return ViewerRequest.Create(RequestKind.Letter, redeemed.User, redeemed.UserInput);
                if (this.Config.AnimalNaming.Enabled && redeemed.IsReward(this.Config.AnimalNaming.RewardName))
                    return ViewerRequest.Create(RequestKind.AnimalName, redeemed.User);
                if (this.Config.ChatGifts.Enabled && redeemed.IsReward(this.Config.ChatGifts.RewardName))
                    return ViewerRequest.Create(RequestKind.Gift, redeemed.User);
                return null;

            case CheerEvent cheer:
                return this.Config.ChatGifts.Enabled && cheer.Bits >= this.Config.ChatGifts.MinBits
                    ? ViewerRequest.Create(RequestKind.Gift, cheer.User)
                    : null;

            case SubscriptionEvent sub:
                // the gifter gets the Junimo instead
                return this.Config.JunimoVisits.Enabled && this.Config.JunimoVisits.Subs && !sub.IsGift
                    ? ViewerRequest.CreateVisit(sub.User, VisitReason.Subscription, sub.Tier)
                    : null;

            case ResubEvent resub:
                return this.Config.JunimoVisits.Enabled && this.Config.JunimoVisits.Subs
                    ? ViewerRequest.CreateVisit(resub.User, VisitReason.Resub, resub.Tier, resub.CumulativeMonths)
                    : null;

            case GiftSubsEvent gift:
                return this.Config.JunimoVisits.Enabled && this.Config.JunimoVisits.GiftedSubs
                    ? ViewerRequest.CreateVisit(gift.User, VisitReason.GiftedSubs, gift.Tier, gift.Total)
                    : null;

            // Follows are free, so only accept them while playing, like chat commands.
            case FollowEvent follow when acceptCommands:
                return this.Config.JunimoVisits.Enabled && this.Config.JunimoVisits.Follows && follow.User is not null
                    ? ViewerRequest.CreateVisit(follow.User, VisitReason.Follow)
                    : null;

            case ChatMessageEvent chat when acceptCommands && this.Config.ChatMode.Enabled:
                return this.RouteCommand(chat, now);

            default:
                return null;
        }
    }

    private ViewerRequest? RouteCommand(ChatMessageEvent chat, DateTimeOffset now)
    {
        string[] parts = chat.Text.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
        if (chat.User is null || parts.Length == 0 || !parts[0].StartsWith('!'))
            return null;

        ChatModeConfig options = this.Config.ChatMode;
        string command = parts[0][1..];
        string text = parts.Length > 1 ? parts[1].Trim() : "";

        ViewerRequest request;
        if (this.Config.ViewerMail.Enabled && IsCommand(options.LetterCommands, command) && text.Length > 0)
            request = ViewerRequest.Create(RequestKind.Letter, chat.User, text);
        else if (this.Config.AnimalNaming.Enabled && IsCommand(options.NameCommands, command))
            request = ViewerRequest.Create(RequestKind.AnimalName, chat.User);
        else if (this.Config.ChatGifts.Enabled && IsCommand(options.GiftCommands, command))
            request = ViewerRequest.Create(RequestKind.Gift, chat.User);
        else
            return null;

        bool canUse = this.Cooldown.TryUse(
            chat.User.Login,
            now,
            TimeSpan.FromSeconds(options.UserCooldownSeconds),
            TimeSpan.FromSeconds(options.GlobalCooldownSeconds)
        );
        return canUse ? request : null;
    }

    private static bool IsCommand(IEnumerable<string> names, string command)
    {
        return names.Any(name => string.Equals(name?.Trim().TrimStart('!'), command, StringComparison.OrdinalIgnoreCase));
    }
}
