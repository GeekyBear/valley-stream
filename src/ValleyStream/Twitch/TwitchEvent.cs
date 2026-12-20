namespace ValleyStream.Twitch;

/// <summary>A Twitch user.</summary>
/// <param name="Login">The unique account name, which only has ASCII letters, digits and underscores.</param>
/// <param name="DisplayName">The name shown in chat, which may be in another alphabet.</param>
internal sealed record TwitchUser(string Login, string DisplayName);

/// <summary>A normalized Twitch event. Must not reference Stardew Valley or SMAPI.</summary>
/// <param name="Id">The unique message ID.</param>
/// <param name="User">The viewer, or <c>null</c> if they're anonymous.</param>
/// <param name="Timestamp">When Twitch sent the event.</param>
internal abstract record TwitchEvent(string Id, TwitchUser? User, DateTimeOffset Timestamp);

/// <summary>A viewer redeemed a custom channel point reward.</summary>
internal sealed record RewardRedeemedEvent(string Id, TwitchUser? User, DateTimeOffset Timestamp, string RewardId, string RewardTitle, int Cost, string UserInput)
    : TwitchEvent(Id, User, Timestamp)
{
    /// <summary>Whether this is the reward with the given name, ignoring capitalization.</summary>
    public bool IsReward(string? name)
    {
        return !string.IsNullOrWhiteSpace(name) && string.Equals(this.RewardTitle.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>A viewer cheered with bits.</summary>
internal sealed record CheerEvent(string Id, TwitchUser? User, DateTimeOffset Timestamp, int Bits, string Message)
    : TwitchEvent(Id, User, Timestamp);

/// <summary>A viewer sent a chat message.</summary>
internal sealed record ChatMessageEvent(string Id, TwitchUser? User, DateTimeOffset Timestamp, string Text)
    : TwitchEvent(Id, User, Timestamp);

/// <summary>A viewer subscribed for the first time, or received a gifted sub.</summary>
/// <param name="Tier">The tier: <c>1000</c>, <c>2000</c> or <c>3000</c>.</param>
/// <param name="IsGift">Whether someone else gifted the sub. The gifter gets a separate <see cref="GiftSubsEvent"/>.</param>
internal sealed record SubscriptionEvent(string Id, TwitchUser? User, DateTimeOffset Timestamp, string Tier, bool IsGift)
    : TwitchEvent(Id, User, Timestamp);

/// <summary>A viewer shared a resub message in chat.</summary>
/// <param name="Tier">The tier: <c>1000</c>, <c>2000</c> or <c>3000</c>.</param>
/// <param name="CumulativeMonths">How many months they've been subscribed in total.</param>
internal sealed record ResubEvent(string Id, TwitchUser? User, DateTimeOffset Timestamp, string Tier, int CumulativeMonths)
    : TwitchEvent(Id, User, Timestamp);

/// <summary>A viewer gifted subs to others. <see cref="TwitchEvent.User"/> is <c>null</c> if they're anonymous.</summary>
/// <param name="Tier">The tier: <c>1000</c>, <c>2000</c> or <c>3000</c>.</param>
/// <param name="Total">How many subs they gifted at once.</param>
internal sealed record GiftSubsEvent(string Id, TwitchUser? User, DateTimeOffset Timestamp, string Tier, int Total)
    : TwitchEvent(Id, User, Timestamp);

/// <summary>A viewer followed the channel.</summary>
internal sealed record FollowEvent(string Id, TwitchUser? User, DateTimeOffset Timestamp)
    : TwitchEvent(Id, User, Timestamp);
