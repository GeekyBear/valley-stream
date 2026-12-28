using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace ValleyStream.Features;

/// <summary>Draws the parts shared by the mod's menus.</summary>
internal static class MenuDrawing
{
    public static void DrawButton(SpriteBatch b, Rectangle area, string text, bool enabled = true)
    {
        bool isHovered = enabled && area.Contains(Game1.getMouseX(), Game1.getMouseY());
        IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(432, 439, 9, 9), area.X, area.Y, area.Width, area.Height, isHovered ? Color.Wheat : Color.White, 4f, drawShadow: false);
        DrawCentered(b, text, area, enabled ? Game1.textColor : Color.Gray);
    }

    public static void DrawCentered(SpriteBatch b, string text, Rectangle area, Color color)
    {
        Vector2 size = Game1.smallFont.MeasureString(text);
        Vector2 position = new(area.X + ((area.Width - size.X) / 2), area.Y + ((area.Height - size.Y) / 2) + 2);
        Utility.drawTextWithShadow(b, text, Game1.smallFont, position, color);
    }

    public static void DrawText(SpriteBatch b, string text, int x, int y, Color? color = null, float scale = 1f)
    {
        Utility.drawTextWithShadow(b, text, Game1.smallFont, new Vector2(x, y), color ?? Game1.textColor, scale);
    }
}
