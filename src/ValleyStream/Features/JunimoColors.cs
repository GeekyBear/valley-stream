using Microsoft.Xna.Framework;

namespace ValleyStream.Features;

/// <summary>The colors viewers can choose for their Junimo.</summary>
internal static class JunimoColors
{
    /// <summary>The colors by name, with the names viewers can use in chat.</summary>
    private static readonly (string Key, Color Color, string[] Aliases)[] Palette =
    {
        ("green", Color.LimeGreen, new[] { "green", "verde" }),
        ("blue", Color.DeepSkyBlue, new[] { "blue", "azul" }),
        ("purple", Color.MediumPurple, new[] { "purple", "violet", "violeta", "morado", "lila" }),
        ("pink", Color.HotPink, new[] { "pink", "rosa", "rosado" }),
        ("red", Color.Tomato, new[] { "red", "rojo" }),
        ("orange", Color.Orange, new[] { "orange", "naranja" }),
        ("yellow", Color.Gold, new[] { "yellow", "gold", "amarillo", "dorado" }),
        ("teal", Color.Turquoise, new[] { "teal", "cyan", "turquesa", "celeste" }),
        ("white", Color.White, new[] { "white", "blanco" }),
        ("gray", Color.DarkGray, new[] { "gray", "grey", "gris" })
    };

    /// <summary>The color keys, in the order they're listed.</summary>
    public static IEnumerable<string> Keys => Palette.Select(entry => entry.Key);

    /// <summary>Get the color key for a name typed in chat, or <c>null</c> if it isn't one.</summary>
    public static string? Parse(string name)
    {
        name = name.Trim().ToLowerInvariant();
        return Palette.FirstOrDefault(entry => entry.Aliases.Contains(name)).Key;
    }

    /// <summary>Get the color for a Junimo.</summary>
    /// <param name="chosen">The color key the viewer chose, if any.</param>
    /// <param name="tier">The viewer's sub tier, if any.</param>
    /// <param name="isAnonymous">Whether it's for an anonymous gifter.</param>
    public static Color Get(string? chosen, string tier, bool isAnonymous = false)
    {
        string key = chosen ?? (isAnonymous ? "purple" : tier switch
        {
            "2000" => "blue",
            "3000" => "yellow",
            _ => "green"
        });
        return Palette.FirstOrDefault(entry => entry.Key == key, Palette[0]).Color;
    }
}
