using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Menus;
using ValleyStream.Persistence;

namespace ValleyStream.Features;

/// <summary>Adds a tab to the collections menu which opens the album of viewer Junimos. This only changes the open menu, never the save.</summary>
internal sealed class JunimoAlbum
{
    /// <summary>The key of the album tab in the collections page. Any number the game doesn't use works.</summary>
    private const int TabKey = 7710;

    /// <summary>The component ID of the album tab, for controllers.</summary>
    private const int TabId = 7710;

    /// <summary>The idle frame in the Junimo texture.</summary>
    private static readonly Rectangle IdleFrame = new(0, 16, 16, 16);

    private readonly FeatureContext Context;
    private readonly Func<IEnumerable<JunimoRecord>> GetJunimos;
    private Texture2D? Icon;

    public JunimoAlbum(FeatureContext context, Func<IEnumerable<JunimoRecord>> getJunimos)
    {
        this.Context = context;
        this.GetJunimos = getJunimos;
    }

    public void Register()
    {
        this.Context.Helper.Events.Display.MenuChanged += this.OnMenuChanged;
        this.Context.Helper.Events.Input.ButtonPressed += this.OnButtonPressed;
    }

    /// <summary>Add the album tab below the other collection tabs.</summary>
    private void OnMenuChanged(object? sender, MenuChangedEventArgs e)
    {
        if (e.NewMenu is not GameMenu menu || !StardewModdingAPI.Context.IsMainPlayer)
            return;

        foreach (CollectionsPage page in menu.pages.OfType<CollectionsPage>())
        {
            if (page.sideTabs.ContainsKey(TabKey) || page.sideTabs.Count == 0)
                continue;

            int x = page.sideTabs.Values.Min(tab => tab.bounds.X);
            int y = page.sideTabs.Values.Max(tab => tab.bounds.Y) + 64;
            ClickableTextureComponent tab = new(TabKey.ToString(), new Rectangle(x, y, 64, 64), "", this.Context.Translate("junimo.album.title"), this.Icon ??= CreateIcon(), new Rectangle(0, 0, 16, 16), 4f)
            {
                myID = TabId,
                upNeighborID = -99998,
                downNeighborID = -99998,
                rightNeighborID = -99998
            };
            page.sideTabs[TabKey] = tab;

            // the game expects a list of items for each tab, so add an empty one in case it's ever selected
            page.collections[TabKey] = new List<List<ClickableTextureComponent>> { new() };
            page.allClickableComponents?.Add(tab);
        }
    }

    /// <summary>Open the album instead of letting the game select the tab.</summary>
    private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        if (!e.Button.IsUseToolButton() && !e.Button.IsActionButton())
            return;
        if (Game1.activeClickableMenu is not GameMenu menu || menu.GetCurrentPage() is not CollectionsPage page || !page.sideTabs.TryGetValue(TabKey, out ClickableTextureComponent? tab))
            return;

        Vector2 cursor = e.Cursor.GetScaledScreenPixels();
        if (!tab.containsPoint((int)cursor.X, (int)cursor.Y))
            return;

        this.Context.Helper.Input.Suppress(e.Button);
        Game1.playSound("smallSelect");
        Game1.activeClickableMenu = new JunimoAlbumMenu(this.Context, this.GetJunimos().ToList(), returnTo: menu);
    }

    /// <summary>Create a green copy of the Junimo idle frame for the tab.</summary>
    private static Texture2D CreateIcon()
    {
        Texture2D source = Game1.content.Load<Texture2D>("Characters\\Junimo");
        Color[] pixels = new Color[IdleFrame.Width * IdleFrame.Height];
        source.GetData(0, IdleFrame, pixels, 0, pixels.Length);

        Color tint = Color.LimeGreen;
        for (int i = 0; i < pixels.Length; i++)
        {
            Color pixel = pixels[i];
            pixels[i] = new Color(pixel.R * tint.R / 255, pixel.G * tint.G / 255, pixel.B * tint.B / 255, pixel.A);
        }

        Texture2D texture = new(Game1.graphics.GraphicsDevice, IdleFrame.Width, IdleFrame.Height);
        texture.SetData(pixels);
        return texture;
    }
}

/// <summary>Shows every viewer Junimo which visited the farm.</summary>
internal sealed class JunimoAlbumMenu : IClickableMenu
{
    private const int Columns = 4;
    private const int Rows = 3;
    private const int CellWidth = 180;
    private const int CellHeight = 150;
    private const int Padding = 48;

    private readonly FeatureContext Context;
    private readonly List<JunimoRecord> Junimos;
    private readonly IClickableMenu ReturnTo;
    private readonly AnimatedSprite Sprite = new("Characters\\Junimo", 8, 16, 16);
    private readonly ClickableTextureComponent BackButton;
    private readonly ClickableTextureComponent ForwardButton;

    private int Page;
    private string HoverText = "";

    /// <param name="context">The shared services.</param>
    /// <param name="junimos">The Junimos to show, in the order they visited.</param>
    /// <param name="returnTo">The menu to show when this one closes.</param>
    public JunimoAlbumMenu(FeatureContext context, List<JunimoRecord> junimos, IClickableMenu returnTo)
        : base(0, 0, (Columns * CellWidth) + (Padding * 2), (Rows * CellHeight) + (Padding * 2) + 64, showUpperRightCloseButton: true)
    {
        this.Context = context;
        this.ReturnTo = returnTo;

        // show the newest Junimos first
        this.Junimos = junimos.OrderByDescending(junimo => junimo.FirstVisitDay).ToList();

        Vector2 position = Utility.getTopLeftPositionForCenteringOnScreen(this.width, this.height);
        this.xPositionOnScreen = (int)position.X;
        this.yPositionOnScreen = (int)position.Y;
        this.initializeUpperRightCloseButton();

        int buttonY = this.yPositionOnScreen + this.height - 64;
        this.BackButton = new ClickableTextureComponent(new Rectangle(this.xPositionOnScreen + Padding, buttonY, 48, 44), Game1.mouseCursors, new Rectangle(352, 495, 12, 11), 4f);
        this.ForwardButton = new ClickableTextureComponent(new Rectangle(this.xPositionOnScreen + this.width - Padding - 48, buttonY, 48, 44), Game1.mouseCursors, new Rectangle(365, 495, 12, 11), 4f);

        this.exitFunction = () => Game1.activeClickableMenu = this.ReturnTo;
    }

    private int PageCount => Math.Max(1, (int)Math.Ceiling(this.Junimos.Count / (double)(Columns * Rows)));

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        base.receiveLeftClick(x, y, playSound);

        if (this.Page > 0 && this.BackButton.containsPoint(x, y))
        {
            this.Page--;
            Game1.playSound("shwip");
        }
        else if (this.Page < this.PageCount - 1 && this.ForwardButton.containsPoint(x, y))
        {
            this.Page++;
            Game1.playSound("shwip");
        }
    }

    public override void receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons b)
    {
        if (b is Microsoft.Xna.Framework.Input.Buttons.LeftTrigger or Microsoft.Xna.Framework.Input.Buttons.LeftShoulder && this.Page > 0)
            this.Page--;
        else if (b is Microsoft.Xna.Framework.Input.Buttons.RightTrigger or Microsoft.Xna.Framework.Input.Buttons.RightShoulder && this.Page < this.PageCount - 1)
            this.Page++;
    }

    public override void performHoverAction(int x, int y)
    {
        base.performHoverAction(x, y);
        this.BackButton.tryHover(x, y);
        this.ForwardButton.tryHover(x, y);

        this.HoverText = "";
        foreach ((JunimoRecord junimo, Rectangle cell) in this.GetVisibleCells())
        {
            if (cell.Contains(x, y))
                this.HoverText = this.Describe(junimo);
        }
    }

    public override void update(GameTime time)
    {
        base.update(time);
        this.Sprite.Animate(time, 8, 4, 150);
    }

    public override void draw(SpriteBatch b)
    {
        if (!Game1.options.showMenuBackground)
            b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.4f);
        Game1.drawDialogueBox(this.xPositionOnScreen, this.yPositionOnScreen - 64, this.width, this.height + 64, false, true);

        // title
        string title = this.Context.Translate("junimo.album.title");
        SpriteText.drawStringWithScrollCenteredAt(b, title, this.xPositionOnScreen + (this.width / 2), this.yPositionOnScreen - 64);

        if (this.Junimos.Count == 0)
        {
            string empty = Game1.parseText(this.Context.Translate("junimo.album.empty"), Game1.smallFont, this.width - (Padding * 2));
            Vector2 size = Game1.smallFont.MeasureString(empty);
            Utility.drawTextWithShadow(b, empty, Game1.smallFont, new Vector2(this.xPositionOnScreen + ((this.width - size.X) / 2), this.yPositionOnScreen + ((this.height - size.Y) / 2)), Game1.textColor);
        }

        // Junimos
        this.Sprite.UpdateSourceRect();
        foreach ((JunimoRecord junimo, Rectangle cell) in this.GetVisibleCells())
        {
            Vector2 spritePosition = new(cell.Center.X - 32, cell.Y + 8);
            b.Draw(Game1.shadowTexture, spritePosition + new Vector2(32, 60), Game1.shadowTexture.Bounds, Color.White * 0.6f, 0f, new Vector2(Game1.shadowTexture.Bounds.Center.X, Game1.shadowTexture.Bounds.Center.Y), 2.5f, SpriteEffects.None, 0.87f);
            b.Draw(this.Sprite.Texture, spritePosition, this.Sprite.SourceRect, JunimoColors.Get(junimo.Color, junimo.Tier), 0f, Vector2.Zero, 4f, SpriteEffects.None, 0.88f);

            string name = this.Fit(this.GetName(junimo), CellWidth - 16);
            Vector2 nameSize = Game1.smallFont.MeasureString(name);
            Utility.drawTextWithShadow(b, name, Game1.smallFont, new Vector2(cell.Center.X - (nameSize.X / 2), cell.Y + 76), Game1.textColor);

            string visits = this.Context.Translate("junimo.album.visits", new { count = junimo.Visits });
            Vector2 visitsSize = Game1.smallFont.MeasureString(visits) * 0.8f;
            Utility.drawTextWithShadow(b, visits, Game1.smallFont, new Vector2(cell.Center.X - (visitsSize.X / 2), cell.Y + 76 + nameSize.Y), Game1.textColor * 0.7f, 0.8f);
        }

        // page buttons
        if (this.Page > 0)
            this.BackButton.draw(b);
        if (this.Page < this.PageCount - 1)
            this.ForwardButton.draw(b);

        base.draw(b);
        if (this.HoverText.Length > 0)
            drawHoverText(b, this.HoverText, Game1.smallFont);
        this.drawMouse(b);
    }

    private IEnumerable<(JunimoRecord Junimo, Rectangle Cell)> GetVisibleCells()
    {
        int perPage = Columns * Rows;
        int left = this.xPositionOnScreen + Padding;
        int top = this.yPositionOnScreen + Padding;
        for (int i = 0; i < perPage; i++)
        {
            int index = (this.Page * perPage) + i;
            if (index >= this.Junimos.Count)
                yield break;

            yield return (this.Junimos[index], new Rectangle(left + ((i % Columns) * CellWidth), top + ((i / Columns) * CellHeight), CellWidth, CellHeight));
        }
    }

    private string Describe(JunimoRecord junimo)
    {
        List<string> lines = new()
        {
            this.GetName(junimo),
            this.Context.Translate("junimo.album.first-visit", new { date = SDate.FromDaysSinceStart(Math.Max(1, junimo.FirstVisitDay)).ToLocaleString() }),
            this.Context.Translate("junimo.album.visits", new { count = junimo.Visits })
        };
        if (junimo.Months > 0)
            lines.Add(this.Context.Translate("junimo.album.months", new { count = junimo.Months }));
        if (junimo.GiftedSubs > 0)
            lines.Add(this.Context.Translate("junimo.album.gifted", new { count = junimo.GiftedSubs }));

        return string.Join("\n", lines.Select(line => GameFont.RemoveMissing(line, Game1.smallFont)));
    }

    private string GetName(JunimoRecord junimo)
    {
        string name = junimo.UserName.Length > 0 ? junimo.UserName : this.Context.Translate("junimo.unnamed");
        return GameFont.RemoveMissing(name, Game1.smallFont);
    }

    /// <summary>Shorten text so it fits a width.</summary>
    private string Fit(string text, int width)
    {
        if (Game1.smallFont.MeasureString(text).X <= width)
            return text;

        while (text.Length > 1 && Game1.smallFont.MeasureString(text + "...").X > width)
            text = text[..^1];
        return text + "...";
    }
}
