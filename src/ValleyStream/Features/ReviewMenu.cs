using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace ValleyStream.Features;

/// <summary>A menu where the streamer approves or rejects what viewers sent, one at a time.</summary>
/// <remarks>The content is hidden until the streamer chooses to see it, since this menu may be visible on the stream.</remarks>
internal sealed class ReviewMenu : IClickableMenu
{
    private const int MaxMenuWidth = 800;
    private const int MaxMenuHeight = 560;
    private const int Padding = 40;
    private const int ArrowSize = 48;
    private const int ButtonHeight = 64;
    private const int ButtonGap = 20;
    private const float MinTextScale = 0.5f;

    /// <summary>How long to ignore clicks after a decision, so a double click can't also decide the next one.</summary>
    private static readonly TimeSpan ClickDelay = TimeSpan.FromMilliseconds(400);

    private readonly FeatureContext Context;
    private readonly Func<IEnumerable<ReviewEntry>> GetEntries;

    // The IDs and neighbors let controllers move between the buttons.
    private readonly ClickableComponent PreviousButton = new(Rectangle.Empty, "previous") { myID = 1, rightNeighborID = 2, downNeighborID = 3 };
    private readonly ClickableComponent NextButton = new(Rectangle.Empty, "next") { myID = 2, leftNeighborID = 1, downNeighborID = 5 };
    private readonly ClickableComponent ShowButton = new(Rectangle.Empty, "show") { myID = 3, rightNeighborID = 4, upNeighborID = 1 };
    private readonly ClickableComponent ApproveButton = new(Rectangle.Empty, "approve") { myID = 4, leftNeighborID = 3, rightNeighborID = 5, upNeighborID = 1 };
    private readonly ClickableComponent RejectButton = new(Rectangle.Empty, "reject") { myID = 5, leftNeighborID = 4, upNeighborID = 2 };

    private ReviewEntry[] Entries;
    private int Index;
    private Rectangle TextArea;

    /// <summary>The wrapped content of the current entry, or <c>null</c> if it's hidden.</summary>
    private string? VisibleText;
    private float TextScale = 1f;

    /// <summary>Whether the streamer already clicked the reject button once.</summary>
    private bool IsConfirmingReject;
    private DateTime IgnoreClicksUntil;

    /// <param name="context">The shared services.</param>
    /// <param name="getEntries">Get everything waiting for approval. There must be at least one entry.</param>
    public ReviewMenu(FeatureContext context, Func<IEnumerable<ReviewEntry>> getEntries)
    {
        this.Context = context;
        this.GetEntries = getEntries;
        this.Entries = getEntries().ToArray();

        this.UpdateLayout();
        this.allClickableComponents = new List<ClickableComponent> { this.PreviousButton, this.NextButton, this.ShowButton, this.ApproveButton, this.RejectButton };
        if (Game1.options.SnappyMenus)
            this.snapToDefaultClickableComponent();
    }

    private ReviewEntry Current => this.Entries[this.Index];

    public override void snapToDefaultClickableComponent()
    {
        this.currentlySnappedComponent = this.ShowButton;
        this.snapCursorToCurrentSnappedComponent();
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        this.UpdateLayout();
        if (this.VisibleText is not null)
            this.ShowText();
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        base.receiveLeftClick(x, y, playSound);
        if (DateTime.UtcNow < this.IgnoreClicksUntil)
            return;

        if (this.PreviousButton.containsPoint(x, y))
            this.Move(-1);
        else if (this.NextButton.containsPoint(x, y))
            this.Move(1);
        else if (this.ShowButton.containsPoint(x, y))
        {
            if (this.VisibleText is null)
                this.ShowText();
            else
                this.VisibleText = null;
            Game1.playSound("smallSelect");
        }
        else if (this.ApproveButton.containsPoint(x, y))
        {
            this.Current.Approve();
            Game1.playSound("newArtifact");
            this.OnDecided();
        }
        else if (this.RejectButton.containsPoint(x, y))
        {
            if (this.IsConfirmingReject)
            {
                this.Current.Reject();
                Game1.playSound("trashcan");
                this.OnDecided();
            }
            else
            {
                this.IsConfirmingReject = true;
                this.IgnoreClicksUntil = DateTime.UtcNow + ClickDelay;
                Game1.playSound("smallSelect");
            }
        }
    }

    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.5f);
        drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White);

        // header
        int left = this.xPositionOnScreen + Padding;
        int top = this.PreviousButton.bounds.Y;
        MenuDrawing.DrawText(b, this.Current.Title, left, top + 8);
        Rectangle countArea = new(this.PreviousButton.bounds.Right, top, this.NextButton.bounds.X - this.PreviousButton.bounds.Right, ArrowSize);
        MenuDrawing.DrawButton(b, this.PreviousButton.bounds, "<", enabled: this.Index > 0);
        MenuDrawing.DrawCentered(b, $"{this.Index + 1}/{this.Entries.Length}", countArea, Game1.textColor);
        MenuDrawing.DrawButton(b, this.NextButton.bounds, ">", enabled: this.Index < this.Entries.Length - 1);
        if (this.Current.HasBlockedWords)
            MenuDrawing.DrawText(b, this.Context.Translate("review-menu.blocked-words"), left, top + ArrowSize + 4, Color.DarkRed);

        // content
        if (this.VisibleText is not null)
            MenuDrawing.DrawText(b, this.VisibleText, this.TextArea.X, this.TextArea.Y, scale: this.TextScale);
        else
            MenuDrawing.DrawCentered(b, Game1.parseText(this.Context.Translate("review-menu.hidden"), Game1.smallFont, this.TextArea.Width), this.TextArea, Color.DimGray);

        // actions
        MenuDrawing.DrawButton(b, this.ShowButton.bounds, this.Context.Translate(this.VisibleText is null ? "review-menu.show" : "review-menu.hide"));
        MenuDrawing.DrawButton(b, this.ApproveButton.bounds, this.Context.Translate("review-menu.approve"));
        MenuDrawing.DrawButton(b, this.RejectButton.bounds, this.Context.Translate(this.IsConfirmingReject ? "review-menu.confirm-reject" : "review-menu.reject"));

        base.draw(b);
        this.drawMouse(b);
    }

    private void UpdateLayout()
    {
        int menuWidth = Math.Min(MaxMenuWidth, Game1.uiViewport.Width - 32);
        int menuHeight = Math.Min(MaxMenuHeight, Game1.uiViewport.Height - 32);
        Vector2 position = Utility.getTopLeftPositionForCenteringOnScreen(menuWidth, menuHeight);
        this.initialize((int)position.X, (int)position.Y, menuWidth, menuHeight, showUpperRightCloseButton: true);

        int left = this.xPositionOnScreen + Padding;
        int right = this.xPositionOnScreen + this.width - Padding;
        int top = this.yPositionOnScreen + Padding;
        this.NextButton.bounds = new Rectangle(right - ArrowSize, top, ArrowSize, ArrowSize);
        this.PreviousButton.bounds = new Rectangle(right - (ArrowSize * 2) - 100, top, ArrowSize, ArrowSize);

        int buttonWidth = (right - left - (ButtonGap * 2)) / 3;
        int buttonTop = this.yPositionOnScreen + this.height - Padding - ButtonHeight;
        ClickableComponent[] buttons = { this.ShowButton, this.ApproveButton, this.RejectButton };
        for (int i = 0; i < buttons.Length; i++)
            buttons[i].bounds = new Rectangle(left + (i * (buttonWidth + ButtonGap)), buttonTop, buttonWidth, ButtonHeight);

        // leave space above for the blocked words warning
        int textTop = top + ArrowSize + 48;
        this.TextArea = new Rectangle(left, textTop, right - left, buttonTop - ButtonGap - textTop);
    }

    /// <summary>Show the content of the current entry, with smaller text if it's too long.</summary>
    private void ShowText()
    {
        // Mark missing characters instead of removing them, so the streamer knows there's something else.
        string text = GameFont.ReplaceMissing(this.Current.Description, Game1.smallFont, '?');
        for (this.TextScale = 1f; ; this.TextScale -= 0.1f)
        {
            this.VisibleText = Game1.parseText(text, Game1.smallFont, (int)(this.TextArea.Width / this.TextScale));
            if (this.TextScale - 0.1f < MinTextScale || Game1.smallFont.MeasureString(this.VisibleText).Y * this.TextScale <= this.TextArea.Height)
                return;
        }
    }

    private void Move(int change)
    {
        int index = Math.Clamp(this.Index + change, 0, this.Entries.Length - 1);
        if (index == this.Index)
            return;

        this.Index = index;
        this.HideAndReset();
        Game1.playSound("shwip");
    }

    /// <summary>Show the next entry, or close the menu if there are none left.</summary>
    private void OnDecided()
    {
        this.HideAndReset();
        this.IgnoreClicksUntil = DateTime.UtcNow + ClickDelay;

        ReviewEntry[] entries = this.GetEntries().ToArray();
        if (entries.Length == 0)
        {
            this.exitThisMenu(playSound: false);
            return;
        }

        this.Entries = entries;
        this.Index = Math.Min(this.Index, entries.Length - 1);
    }

    private void HideAndReset()
    {
        this.VisibleText = null;
        this.IsConfirmingReject = false;
    }
}
