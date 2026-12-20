using ValleyStream.Twitch;

namespace ValleyStream.Core;

/// <summary>What a viewer asked for.</summary>
internal enum RequestKind
{
    Letter,
    AnimalName,
    Gift,
    JunimoVisit
}

/// <summary>Why a viewer gets a Junimo visit.</summary>
internal enum VisitReason
{
    Subscription,
    Resub,
    GiftedSubs,
    Follow
}

/// <summary>Something a viewer asked for, regardless of whether they used points, bits or a chat command.</summary>
internal sealed class ViewerRequest
{
    public RequestKind Kind { get; set; }

    /// <summary>The viewer's account name, or <c>null</c> if they're anonymous.</summary>
    public string? UserLogin { get; set; }

    /// <summary>The viewer's display name, or <c>null</c> if they're anonymous.</summary>
    public string? UserDisplayName { get; set; }

    /// <summary>The viewer's unfiltered text, if any.</summary>
    public string Text { get; set; } = "";

    /// <summary>For a Junimo visit, why the viewer gets it.</summary>
    public VisitReason Reason { get; set; }

    /// <summary>For a Junimo visit from a sub, the tier: <c>1000</c>, <c>2000</c> or <c>3000</c>.</summary>
    public string Tier { get; set; } = "";

    /// <summary>For a Junimo visit, how many subs were gifted, or how many months the viewer has been subscribed.</summary>
    public int Count { get; set; }

    public static ViewerRequest Create(RequestKind kind, TwitchUser? user, string text = "")
    {
        return new ViewerRequest { Kind = kind, UserLogin = user?.Login, UserDisplayName = user?.DisplayName, Text = text };
    }

    public static ViewerRequest CreateVisit(TwitchUser? user, VisitReason reason, string tier = "", int count = 0)
    {
        ViewerRequest request = Create(RequestKind.JunimoVisit, user);
        request.Reason = reason;
        request.Tier = tier;
        request.Count = count;
        return request;
    }
}
