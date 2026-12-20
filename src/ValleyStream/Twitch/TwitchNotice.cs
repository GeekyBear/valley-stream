namespace ValleyStream.Twitch;

/// <summary>A change in the Twitch connection that the streamer or the log may need to know about. Never contains credentials.</summary>
internal abstract record TwitchNotice;

/// <summary>The streamer must enter a code on the Twitch site to sign in.</summary>
internal sealed record LoginCodeNotice(string UserCode, string VerificationUri) : TwitchNotice;

/// <summary>The sign-in attempt ended without success.</summary>
/// <param name="Reason">The technical reason.</param>
/// <param name="IsExpired">Whether the streamer didn't enter the code in time.</param>
internal sealed record LoginFailedNotice(string Reason, bool IsExpired) : TwitchNotice;

/// <summary>There's no valid session, so the streamer must sign in again.</summary>
internal sealed record LoginRequiredNotice : TwitchNotice;

/// <summary>Events are being received.</summary>
internal sealed record ConnectedNotice(string Login) : TwitchNotice;

/// <summary>The connection failed and will be retried.</summary>
/// <param name="Attempt">The number of consecutive failures, starting from 1.</param>
internal sealed record ConnectionLostNotice(int Attempt, string Reason) : TwitchNotice;

/// <summary>Twitch won't send one type of event, but the others still work.</summary>
internal sealed record SubscriptionUnavailableNotice(string Type, string Reason) : TwitchNotice;

/// <summary>Technical detail for the log.</summary>
internal sealed record DiagnosticNotice(string Message) : TwitchNotice;

/// <summary>The session was approved before the mod asked for some permissions, so the streamer must sign in again to use the features which need them.</summary>
/// <param name="Scopes">The missing Twitch scopes.</param>
internal sealed record MissingScopesNotice(IReadOnlyList<string> Scopes) : TwitchNotice;
