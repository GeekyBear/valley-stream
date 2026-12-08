using StardewModdingAPI;
using StardewValley;
using StardewValley.ItemTypeDefinitions;
using ValleyStream.Core;
using ValleyStream.Persistence;

namespace ValleyStream.Features;

/// <summary>The services shared by the features.</summary>
internal sealed record FeatureContext(IModHelper Helper, IMonitor Monitor, string ModId, WordFilter Filter, ModDataStore Store, Action<string> ShowHudMessage)
{
    /// <summary>Get a translated text.</summary>
    public string Translate(string key, object? tokens = null) => this.Helper.Translation.Get(key, tokens);

    /// <summary>Log a translated text and show it in the game.</summary>
    public void Announce(string key, object? tokens = null)
    {
        string text = this.Translate(key, tokens);
        this.Monitor.Log(text, LogLevel.Info);
        this.ShowHudMessage(text);
    }

    /// <summary>Call a method when the main screen returns to the title. SMAPI also raises the event when a split-screen player leaves, while the save is still loaded.</summary>
    public void OnSaveClosed(Action action)
    {
        this.Helper.Events.GameLoop.ReturnedToTitle += (_, _) =>
        {
            if (Context.ScreenId == 0)
                action();
        };
    }

    /// <summary>Check that the features can be used in the current game, and log the reason if not.</summary>
    public bool CheckCanUse()
    {
        if (!Context.IsWorldReady)
            this.Monitor.Log(this.Translate("command.save-required"), LogLevel.Info);
        else if (!Context.IsMainPlayer)
            this.Monitor.Log(this.Translate("multiplayer.host-only"), LogLevel.Info);
        else
            return true;

        return false;
    }

    /// <summary>Get a viewer's name with only safe characters, or an empty string if they're anonymous.</summary>
    public string GetSafeName(ViewerRequest request)
    {
        // the display name may be in an alphabet the game can't draw
        string name = LetterText.CleanName(request.UserDisplayName ?? "", GameFont.CanDrawInLetter);
        return name.Length > 0 ? name : LetterText.CleanName(request.UserLogin ?? "", GameFont.CanDrawInLetter);
    }

    /// <summary>Choose a random item from a list edited by the streamer, or <c>null</c> if none are valid.</summary>
    public string? ChooseItem(IEnumerable<string> itemIds)
    {
        List<string> validIds = new();
        foreach (string id in itemIds)
        {
            ParsedItemData? item = string.IsNullOrWhiteSpace(id) ? null : ItemRegistry.GetData(id.Trim());
            if (item is null || item.QualifiedItemId.Any(c => c == '%' || char.IsWhiteSpace(c)))
                this.Monitor.LogOnce(this.Translate("mail.invalid-gift", new { id }), LogLevel.Warn);
            else
                validIds.Add(item.QualifiedItemId);
        }

        return validIds.Count > 0 ? validIds[Random.Shared.Next(validIds.Count)] : null;
    }
}
