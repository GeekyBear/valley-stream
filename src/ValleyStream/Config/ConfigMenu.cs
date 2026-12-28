using StardewModdingAPI;

namespace ValleyStream.Config;

/// <summary>Adds the mod options to Generic Mod Config Menu, if it's installed.</summary>
internal sealed class ConfigMenu
{
    private const string FilterPageId = "filter";

    private readonly IModHelper Helper;
    private readonly IManifest Manifest;
    private readonly ModConfig Config;
    private readonly Action OnSaved;

    /// <param name="helper">The SMAPI helper for this mod.</param>
    /// <param name="manifest">This mod's manifest.</param>
    /// <param name="config">The options to edit. The same instance is kept when they're changed or reset.</param>
    /// <param name="onSaved">Called after the options change.</param>
    public ConfigMenu(IModHelper helper, IManifest manifest, ModConfig config, Action onSaved)
    {
        this.Helper = helper;
        this.Manifest = manifest;
        this.Config = config;
        this.OnSaved = onSaved;
    }

    /// <summary>Register the options. This must be called after all mods are loaded.</summary>
    public void Register()
    {
        IGenericModConfigMenuApi? menu = this.Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
        if (menu is null)
            return;

        ModConfig config = this.Config;
        menu.Register(
            this.Manifest,
            reset: () => config.CopyFrom(new ModConfig()),
            save: () =>
            {
                config.Normalize();
                this.Helper.WriteConfig(config);
                this.OnSaved();
            }
        );

        this.AddSection(menu, "mail");
        this.AddBool(menu, "enabled", () => config.ViewerMail.Enabled, value => config.ViewerMail.Enabled = value);
        this.AddText(menu, "reward", () => config.ViewerMail.RewardName, value => config.ViewerMail.RewardName = value);
        this.AddBool(menu, "approval", () => config.ViewerMail.RequireApproval, value => config.ViewerMail.RequireApproval = value);
        this.AddNumber(menu, "gift-chance", () => config.ViewerMail.GiftChance, value => config.ViewerMail.GiftChance = value, 0, 100, 5, value => $"{value}%");
        this.AddList(menu, "items", () => config.ViewerMail.GiftItemIds, value => config.ViewerMail.GiftItemIds = value);

        this.AddSection(menu, "polls");
        this.AddBool(menu, "enabled", () => config.ChatPolls.Enabled, value => config.ChatPolls.Enabled = value);
        menu.AddKeybindList(this.Manifest, () => config.ChatPolls.MenuKey, value => config.ChatPolls.MenuKey = value, this.Text("config.poll-key.name"), this.Text("config.poll-key.tooltip"));
        this.AddNumber(menu, "result-seconds", () => config.ChatPolls.ResultSeconds, value => config.ChatPolls.ResultSeconds = value, 5, 120, 5, this.FormatSeconds);

        this.AddSection(menu, "animals");
        this.AddBool(menu, "enabled", () => config.AnimalNaming.Enabled, value => config.AnimalNaming.Enabled = value);
        this.AddText(menu, "reward", () => config.AnimalNaming.RewardName, value => config.AnimalNaming.RewardName = value);
        this.AddBool(menu, "approval", () => config.AnimalNaming.RequireApproval, value => config.AnimalNaming.RequireApproval = value);

        this.AddSection(menu, "gifts");
        this.AddBool(menu, "enabled", () => config.ChatGifts.Enabled, value => config.ChatGifts.Enabled = value);
        this.AddText(menu, "reward", () => config.ChatGifts.RewardName, value => config.ChatGifts.RewardName = value);
        this.AddNumber(menu, "min-bits", () => config.ChatGifts.MinBits, value => config.ChatGifts.MinBits = value);
        this.AddList(menu, "items", () => config.ChatGifts.ItemIds, value => config.ChatGifts.ItemIds = value);

        this.AddSection(menu, "junimos");
        this.AddBool(menu, "enabled", () => config.JunimoVisits.Enabled, value => config.JunimoVisits.Enabled = value);
        this.AddBool(menu, "junimo-subs", () => config.JunimoVisits.Subs, value => config.JunimoVisits.Subs = value);
        this.AddBool(menu, "junimo-gifted-subs", () => config.JunimoVisits.GiftedSubs, value => config.JunimoVisits.GiftedSubs = value);
        this.AddBool(menu, "junimo-follows", () => config.JunimoVisits.Follows, value => config.JunimoVisits.Follows = value);
        this.AddNumber(menu, "junimo-seconds", () => config.JunimoVisits.VisitSeconds, value => config.JunimoVisits.VisitSeconds = value, JunimoVisitsConfig.MinVisitSeconds, JunimoVisitsConfig.MaxVisitSeconds, 15, this.FormatSeconds);
        this.AddNumber(menu, "junimo-max", () => config.JunimoVisits.MaxVisible, value => config.JunimoVisits.MaxVisible = value, 1, JunimoVisitsConfig.MaxVisibleLimit);
        this.AddBool(menu, "junimo-gift", () => config.JunimoVisits.LeaveGift, value => config.JunimoVisits.LeaveGift = value);
        this.AddBool(menu, "junimo-wrap", () => config.JunimoVisits.WrapGift, value => config.JunimoVisits.WrapGift = value);
        this.AddList(menu, "items", () => config.JunimoVisits.GiftItemIds, value => config.JunimoVisits.GiftItemIds = value);
        this.AddBool(menu, "junimo-help", () => config.JunimoVisits.HelpWithCrops, value => config.JunimoVisits.HelpWithCrops = value);
        this.AddBool(menu, "junimo-colors", () => config.JunimoVisits.ChatColors, value => config.JunimoVisits.ChatColors = value);
        this.AddBool(menu, "junimo-reactions", () => config.JunimoVisits.ChatReactions, value => config.JunimoVisits.ChatReactions = value);
        this.AddList(menu, "junimo-color-commands", () => config.JunimoVisits.ColorCommands, value => config.JunimoVisits.ColorCommands = value);
        this.AddList(menu, "junimo-wave-commands", () => config.JunimoVisits.WaveCommands, value => config.JunimoVisits.WaveCommands = value);
        this.AddList(menu, "junimo-dance-commands", () => config.JunimoVisits.DanceCommands, value => config.JunimoVisits.DanceCommands = value);
        menu.AddKeybindList(this.Manifest, () => config.JunimoVisits.NameTagKey, value => config.JunimoVisits.NameTagKey = value, this.Text("config.junimo-tag-key.name"), this.Text("config.junimo-tag-key.tooltip"));

        this.AddSection(menu, "chat-mode");
        menu.AddParagraph(this.Manifest, this.Text("config.chat-mode.description"));
        this.AddBool(menu, "enabled", () => config.ChatMode.Enabled, value => config.ChatMode.Enabled = value);
        this.AddNumber(menu, "user-cooldown", () => config.ChatMode.UserCooldownSeconds, value => config.ChatMode.UserCooldownSeconds = value, 0, 3600, 30, this.FormatSeconds);
        this.AddNumber(menu, "global-cooldown", () => config.ChatMode.GlobalCooldownSeconds, value => config.ChatMode.GlobalCooldownSeconds = value, 0, 600, 5, this.FormatSeconds);
        this.AddList(menu, "letter-commands", () => config.ChatMode.LetterCommands, value => config.ChatMode.LetterCommands = value);
        this.AddList(menu, "name-commands", () => config.ChatMode.NameCommands, value => config.ChatMode.NameCommands = value);
        this.AddList(menu, "gift-commands", () => config.ChatMode.GiftCommands, value => config.ChatMode.GiftCommands = value);

        this.AddSection(menu, "review");
        menu.AddKeybindList(this.Manifest, () => config.Review.MenuKey, value => config.Review.MenuKey = value, this.Text("config.review-key.name"), this.Text("config.review-key.tooltip"));

        // use a separate page so the blocked words aren't shown on stream by accident
        this.AddSection(menu, "filter");
        menu.AddPageLink(this.Manifest, FilterPageId, this.Text("config.filter.link"), this.Text("config.filter.warning"));
        menu.AddPage(this.Manifest, FilterPageId, this.Text("config.section.filter"));
        menu.AddParagraph(this.Manifest, this.Text("config.filter.description"));
        this.AddList(menu, "blocked-words", () => config.BlockedWords, value => config.BlockedWords = value);
    }

    private void AddSection(IGenericModConfigMenuApi menu, string key) => menu.AddSectionTitle(this.Manifest, this.Text($"config.section.{key}"));

    private void AddBool(IGenericModConfigMenuApi menu, string key, Func<bool> get, Action<bool> set)
    {
        menu.AddBoolOption(this.Manifest, get, set, this.Text($"config.{key}.name"), this.Text($"config.{key}.tooltip"));
    }

    private void AddNumber(IGenericModConfigMenuApi menu, string key, Func<int> get, Action<int> set, int? min = null, int? max = null, int? interval = null, Func<int, string>? format = null)
    {
        menu.AddNumberOption(this.Manifest, get, set, this.Text($"config.{key}.name"), this.Text($"config.{key}.tooltip"), min, max, interval, format);
    }

    private void AddText(IGenericModConfigMenuApi menu, string key, Func<string> get, Action<string> set)
    {
        menu.AddTextOption(this.Manifest, get, set, this.Text($"config.{key}.name"), this.Text($"config.{key}.tooltip"));
    }

    /// <summary>Add a list which is edited as comma-separated text.</summary>
    private void AddList(IGenericModConfigMenuApi menu, string key, Func<List<string>> get, Action<List<string>> set)
    {
        this.AddText(
            menu,
            key,
            () => string.Join(", ", get()),
            value => set(value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList())
        );
    }

    private string FormatSeconds(int seconds) => this.Helper.Translation.Get("config.seconds", new { seconds });

    private Func<string> Text(string key) => () => this.Helper.Translation.Get(key);
}
