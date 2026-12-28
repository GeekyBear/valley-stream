using StardewModdingAPI.Events;
using StardewValley;
using ValleyStream.Config;
using ValleyStream.Core;

namespace ValleyStream.Features;

/// <summary>Opens a menu to approve or reject what viewers sent, without using the console.</summary>
internal sealed class ReviewPanel
{
    private readonly FeatureContext Context;
    private readonly ModConfig Config;
    private readonly Func<IEnumerable<ReviewEntry>> GetEntries;

    /// <param name="context">The shared services.</param>
    /// <param name="config">The mod options.</param>
    /// <param name="getEntries">Get everything waiting for approval.</param>
    public ReviewPanel(FeatureContext context, ModConfig config, Func<IEnumerable<ReviewEntry>> getEntries)
    {
        this.Context = context;
        this.Config = config;
        this.GetEntries = getEntries;
    }

    public void Register() => this.Context.Helper.Events.Input.ButtonsChanged += this.OnButtonsChanged;

    /// <summary>Open or close the menu.</summary>
    private void OnButtonsChanged(object? sender, ButtonsChangedEventArgs e)
    {
        if (!this.Config.Review.MenuKey.JustPressed())
            return;

        ReviewMenu? openMenu = Game1.activeClickableMenu as ReviewMenu;
        if (openMenu is null && !SafeStateGate.IsSafe())
            return;

        this.Context.Helper.Input.SuppressActiveKeybinds(this.Config.Review.MenuKey);
        if (openMenu is not null)
            openMenu.exitThisMenu();
        else if (this.GetEntries().Any())
            Game1.activeClickableMenu = new ReviewMenu(this.Context, this.GetEntries);
        else
            this.Context.ShowHudMessage(this.Context.Translate("review.none.hud"));
    }
}
