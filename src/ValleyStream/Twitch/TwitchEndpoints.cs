namespace ValleyStream.Twitch;

/// <summary>The Twitch URLs to call, which can be replaced to test against a local server.</summary>
internal sealed record TwitchEndpoints(string Auth, string Subscriptions, Uri WebSocket)
{
    public static TwitchEndpoints Production { get; } = new(
        Auth: "https://id.twitch.tv/oauth2",
        Subscriptions: "https://api.twitch.tv/helix/eventsub/subscriptions",
        WebSocket: new Uri("wss://eventsub.wss.twitch.tv/ws?keepalive_timeout_seconds=30")
    );
}
