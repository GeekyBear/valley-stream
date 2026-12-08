using System.Text;

namespace ValleyStream.Features;

/// <summary>Makes viewer text safe to use in the game.</summary>
/// <remarks>
/// The game runs commands found in letters, like <c>%item</c> and <c>%action</c>. This only keeps characters known to be
/// safe, so viewers can't use commands, including any added in later game versions.
/// </remarks>
internal static class LetterText
{
    private const int MaxTextLength = 500;
    private const int MaxNameLength = 30;
    private const int MaxWordLength = 25;

    private const string SafePunctuation = ".,;:!?¡¿'\"()-_/&*#";
    private const string SafeNamePunctuation = "_-'.";

    /// <summary>Clean a letter's text. The result may be empty.</summary>
    /// <param name="text">The viewer's text.</param>
    /// <param name="canDraw">Whether the game's font has a letter.</param>
    public static string CleanText(string text, Func<char, bool> canDraw) => Clean(text, canDraw, MaxTextLength, SafePunctuation);

    /// <summary>Clean a viewer's name. The result may be empty.</summary>
    /// <inheritdoc cref="CleanText" path="/param" />
    public static string CleanName(string name, Func<char, bool> canDraw) => Clean(name, canDraw, MaxNameLength, SafeNamePunctuation);

    /// <summary>Split very long words, which would otherwise overflow the letter.</summary>
    public static string BreakLongWords(string text)
    {
        return string.Join(' ', text.Split(' ').SelectMany(word => word.Chunk(MaxWordLength)).Select(chunk => new string(chunk)));
    }

    /// <summary>Get the raw mail data for a letter.</summary>
    /// <param name="body">The letter text, including the signature.</param>
    /// <param name="title">The title shown in the collections menu.</param>
    /// <param name="giftItemId">The qualified ID of the attached item, if any.</param>
    public static string Build(string body, string title, string? giftItemId)
    {
        string gift = giftItemId is null ? "" : $"%item id {giftItemId} 1 %%";
        return $"{body}{gift}[#]{title}";
    }

    private static string Clean(string text, Func<char, bool> canDraw, int maxLength, string punctuation)
    {
        // The font has no emoji or other surrogate pairs, and unpaired ones can't be normalized.
        string normalized = new string(text.Where(c => !char.IsSurrogate(c)).ToArray()).Normalize(NormalizationForm.FormC);

        StringBuilder result = new();
        foreach (char original in normalized)
        {
            if (char.IsWhiteSpace(original))
            {
                if (result.Length > 0 && result[^1] != ' ')
                    result.Append(' ');
                continue;
            }

            char c = original switch
            {
                '‘' or '’' or '´' or '`' => '\'',
                '“' or '”' or '«' or '»' => '"',
                '–' or '—' => '-',
                _ => original
            };

            if (punctuation.Contains(c) || IsAsciiLetterOrDigit(c) || (char.IsLetter(c) && canDraw(c)))
                result.Append(c);
            else if (c == '…')
                result.Append("...");
            else if (char.IsLetter(c))
            {
                // try the same letter without accents
                char plain = c.ToString().Normalize(NormalizationForm.FormD)[0];
                if (IsAsciiLetterOrDigit(plain) || (plain != c && canDraw(plain)))
                    result.Append(plain);
            }
        }

        if (result.Length > maxLength)
            result.Length = maxLength;
        return result.ToString().Trim();
    }

    private static bool IsAsciiLetterOrDigit(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9');
}
