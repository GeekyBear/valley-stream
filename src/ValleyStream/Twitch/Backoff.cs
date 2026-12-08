namespace ValleyStream.Twitch;

/// <summary>Calculates how long to wait between retries.</summary>
internal static class Backoff
{
    /// <summary>Get an exponential delay between about 1 and 60 seconds, with jitter so clients don't all retry at once.</summary>
    /// <param name="attempt">The number of consecutive failures, starting from 1.</param>
    public static TimeSpan GetDelay(int attempt)
    {
        double seconds = Math.Pow(2, Math.Clamp(attempt - 1, 0, 6));
        double jitter = 0.75 + (Random.Shared.NextDouble() * 0.5);
        return TimeSpan.FromSeconds(Math.Min(60, seconds * jitter));
    }
}
