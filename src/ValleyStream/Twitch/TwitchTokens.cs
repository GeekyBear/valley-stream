namespace ValleyStream.Twitch;

/// <summary>The credentials for a signed-in Twitch account.</summary>
/// <remarks>This is deliberately not a record, so the generated <c>ToString</c> can't leak the tokens.</remarks>
internal sealed class TwitchTokens
{
    public string AccessToken { get; set; } = "";

    /// <summary>The token used to get a new access token. Twitch invalidates it after a single use.</summary>
    public string RefreshToken { get; set; } = "";

    public override string ToString() => "TwitchTokens [redacted]";
}
