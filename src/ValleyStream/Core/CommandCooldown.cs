namespace ValleyStream.Core;

/// <summary>Limits how often chat commands can be used.</summary>
internal sealed class CommandCooldown
{
    private readonly Dictionary<string, DateTimeOffset> LastUseByUser = new(StringComparer.OrdinalIgnoreCase);
    private DateTimeOffset? LastUse;

    /// <summary>Start the cooldowns if a viewer can use a command now.</summary>
    /// <returns>Whether the command can be used.</returns>
    public bool TryUse(string userLogin, DateTimeOffset now, TimeSpan userCooldown, TimeSpan globalCooldown)
    {
        if (now - this.LastUse < globalCooldown)
            return false;
        if (this.LastUseByUser.TryGetValue(userLogin, out DateTimeOffset lastUserUse) && now - lastUserUse < userCooldown)
            return false;

        // forget viewers who can use commands again, so this doesn't grow forever
        foreach (string expired in this.LastUseByUser.Where(pair => now - pair.Value >= userCooldown).Select(pair => pair.Key).ToArray())
            this.LastUseByUser.Remove(expired);

        this.LastUse = now;
        this.LastUseByUser[userLogin] = now;
        return true;
    }
}
