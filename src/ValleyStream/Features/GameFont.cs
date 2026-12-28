using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace ValleyStream.Features;

/// <summary>Checks which characters the game's fonts can draw.</summary>
internal static class GameFont
{
    /// <summary>The letters in the game's Latin letter font, besides those in Latin-1 and Cyrillic.</summary>
    private const string ExtendedLatinLetters = "ŒœĞğİıŞşŐőŰűĄąĆćĘęŁłŃńŹźŻżŚś";

    /// <summary>Whether the letter font for the current language has a letter.</summary>
    public static bool CanDrawInLetter(char c)
    {
        // Other languages use a font which skips missing characters, instead of drawing the wrong ones.
        return
            !LocalizedContentManager.CurrentLanguageLatin
            || c <= 'ÿ'
            || c is >= 'А' and <= 'я'
            || ExtendedLatinLetters.Contains(c);
    }

    /// <summary>Replace characters a font can't draw, which may cause an error.</summary>
    public static string ReplaceMissing(string text, SpriteFont font, char replacement)
    {
        return new string(text.Select(c => c == '\n' || font.Characters.Contains(c) ? c : replacement).ToArray());
    }

    /// <summary>Remove characters a font can't draw, which may cause an error.</summary>
    public static string RemoveMissing(string text, SpriteFont font)
    {
        return new string(text.Where(c => c == '\n' || font.Characters.Contains(c)).ToArray());
    }
}
