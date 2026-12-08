using ValleyStream.Twitch;

namespace ValleyStream.Core;

/// <summary>What a viewer asked for.</summary>
internal enum RequestKind
{
    Letter,
    AnimalName,
    Gift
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

    public static ViewerRequest Create(RequestKind kind, TwitchUser? user, string text = "")
    {
        return new ViewerRequest { Kind = kind, UserLogin = user?.Login, UserDisplayName = user?.DisplayName, Text = text };
    }
}
