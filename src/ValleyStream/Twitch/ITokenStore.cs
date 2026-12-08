namespace ValleyStream.Twitch;

/// <summary>Persists the Twitch credentials between game sessions.</summary>
internal interface ITokenStore
{
    TwitchTokens? Load();

    void Save(TwitchTokens tokens);

    void Clear();
}
