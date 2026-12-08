using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace ValleyStream.Features;

/// <summary>A menu where the streamer writes and starts a poll.</summary>
internal sealed class PollMenu : IClickableMenu
{
    private const int MenuWidth = 800;
    private const int MenuHeight = 560;
    private const int Padding = 40;
    private const int LabelWidth = 190;
    private const int RowHeight = 64;
    private const int SecondsStep = 15;

    private readonly FeatureContext Context;
    private readonly Action<string, string[], int> OnStart;

    /// <summary>The question, followed by the options.</summary>
    private readonly TextBox[] TextBoxes;
    private readonly string[] Labels;

    private Rectangle LessTimeButton;
    private Rectangle MoreTimeButton;
    private Rectangle StartButton;
    private int Seconds = 60;

    /// <param name="context">The shared services.</param>
    /// <param name="onStart">Starts a poll with the given question, options and seconds.</param>
    public PollMenu(FeatureContext context, Action<string, string[], int> onStart)
    {
        this.Context = context;
        this.OnStart = onStart;

        this.Labels = Enumerable.Range(0, ChatPolls.MaxOptions + 1)
            .Select(i => i == 0 ? context.Translate("poll-menu.question") : context.Translate("poll-menu.option", new { number = i }))
            .ToArray();

        Texture2D texture = Game1.content.Load<Texture2D>("LooseSprites/textBox");
        this.TextBoxes = this.Labels.Select(label => new TextBox(texture, null, Game1.smallFont, Game1.textColor) { TitleText = label }).ToArray();
        foreach (TextBox textBox in this.TextBoxes)
        {
            textBox.OnTabPressed += this.SelectNext;
            textBox.OnEnterPressed += this.SelectNext;
        }

        this.UpdateLayout();
        this.TextBoxes[0].Selected = true;
    }

    private string[] Options => this.TextBoxes.Skip(1).Select(textBox => textBox.Text.Trim()).Where(text => text.Length > 0).ToArray();

    private bool CanStart => this.TextBoxes[0].Text.Trim().Length > 0 && this.Options.Length >= ChatPolls.MinOptions;

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => this.UpdateLayout();

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        base.receiveLeftClick(x, y, playSound);

        foreach (TextBox textBox in this.TextBoxes)
            textBox.Update();

        if (this.LessTimeButton.Contains(x, y))
            this.ChangeSeconds(-SecondsStep);
        else if (this.MoreTimeButton.Contains(x, y))
            this.ChangeSeconds(SecondsStep);
        else if (this.StartButton.Contains(x, y) && this.CanStart)
        {
            string question = this.TextBoxes[0].Text.Trim();
            string[] options = this.Options;
            this.exitThisMenu();
            this.OnStart(question, options, this.Seconds);
        }
    }

    public override void receiveKeyPress(Keys key)
    {
        // don't call the base method, which closes the menu when typing the letter bound to the game menu
        if (key == Keys.Escape)
            this.exitThisMenu();
    }

    public override void receiveGamePadButton(Buttons button)
    {
        if (button == Buttons.B)
            this.exitThisMenu();
    }

    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.5f);
        drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White);

        for (int i = 0; i < this.TextBoxes.Length; i++)
        {
            TextBox textBox = this.TextBoxes[i];
            DrawText(b, this.Labels[i], this.xPositionOnScreen + Padding, textBox.Y + 12);
            textBox.Draw(b);
        }

        Rectangle secondsArea = new(this.LessTimeButton.Right, this.LessTimeButton.Y, this.MoreTimeButton.X - this.LessTimeButton.Right, this.LessTimeButton.Height);
        DrawText(b, this.Context.Translate("poll-menu.duration"), this.xPositionOnScreen + Padding, this.LessTimeButton.Y + 8);
        DrawButton(b, this.LessTimeButton, "-", enabled: this.Seconds > ChatPolls.MinSeconds);
        DrawCentered(b, this.Context.Translate("config.seconds", new { seconds = this.Seconds }), secondsArea, Game1.textColor);
        DrawButton(b, this.MoreTimeButton, "+", enabled: this.Seconds < ChatPolls.MaxSeconds);
        DrawButton(b, this.StartButton, this.Context.Translate("poll-menu.start"), this.CanStart);

        base.draw(b);
        this.drawMouse(b);
    }

    /// <summary>Stop sending typed text to the menu when it closes.</summary>
    protected override void cleanupBeforeExit()
    {
        foreach (TextBox textBox in this.TextBoxes)
            textBox.Selected = false;
        base.cleanupBeforeExit();
    }

    private void UpdateLayout()
    {
        Vector2 position = Utility.getTopLeftPositionForCenteringOnScreen(MenuWidth, MenuHeight);
        this.initialize((int)position.X, (int)position.Y, MenuWidth, MenuHeight, showUpperRightCloseButton: true);

        int left = this.xPositionOnScreen + Padding + LabelWidth;
        int top = this.yPositionOnScreen + Padding;
        for (int i = 0; i < this.TextBoxes.Length; i++)
        {
            this.TextBoxes[i].X = left;
            this.TextBoxes[i].Y = top + (i * RowHeight);
            this.TextBoxes[i].Width = MenuWidth - LabelWidth - (Padding * 2);
        }

        int durationTop = top + (this.TextBoxes.Length * RowHeight);
        this.LessTimeButton = new Rectangle(left, durationTop, 48, 48);
        this.MoreTimeButton = new Rectangle(left + 220, durationTop, 48, 48);
        this.StartButton = new Rectangle(this.xPositionOnScreen + (MenuWidth / 2) - 140, durationTop + RowHeight + 12, 280, 64);
    }

    private void SelectNext(TextBox current)
    {
        int next = (Array.IndexOf(this.TextBoxes, current) + 1) % this.TextBoxes.Length;
        current.Selected = false;
        this.TextBoxes[next].Selected = true;
    }

    private void ChangeSeconds(int change)
    {
        this.Seconds = Math.Clamp(this.Seconds + change, ChatPolls.MinSeconds, ChatPolls.MaxSeconds);
        Game1.playSound("smallSelect");
    }

    private static void DrawButton(SpriteBatch b, Rectangle area, string text, bool enabled)
    {
        bool isHovered = enabled && area.Contains(Game1.getMouseX(), Game1.getMouseY());
        drawTextureBox(b, Game1.mouseCursors, new Rectangle(432, 439, 9, 9), area.X, area.Y, area.Width, area.Height, isHovered ? Color.Wheat : Color.White, 4f, drawShadow: false);
        DrawCentered(b, text, area, enabled ? Game1.textColor : Color.Gray);
    }

    private static void DrawCentered(SpriteBatch b, string text, Rectangle area, Color color)
    {
        Vector2 size = Game1.smallFont.MeasureString(text);
        Vector2 position = new(area.X + ((area.Width - size.X) / 2), area.Y + ((area.Height - size.Y) / 2) + 2);
        Utility.drawTextWithShadow(b, text, Game1.smallFont, position, color);
    }

    private static void DrawText(SpriteBatch b, string text, int x, int y)
    {
        Utility.drawTextWithShadow(b, text, Game1.smallFont, new Vector2(x, y), Game1.textColor);
    }
}
