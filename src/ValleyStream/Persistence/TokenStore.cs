using StardewModdingAPI;
using ValleyStream.Twitch;

namespace ValleyStream.Persistence;

/// <summary>Saves the Twitch credentials in SMAPI's global app data, outside the mod folder and <c>config.json</c>.</summary>
internal sealed class TokenStore : ITokenStore
{
    private const string Key = "twitch-session";

    private readonly IDataHelper Data;

    public TokenStore(IDataHelper data)
    {
        this.Data = data;
    }

    public TwitchTokens? Load() => this.Data.ReadGlobalData<TwitchTokens>(Key);

    public void Save(TwitchTokens tokens) => this.Data.WriteGlobalData(Key, tokens);

    public void Clear() => this.Data.WriteGlobalData<TwitchTokens>(Key, null);
}
