using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ValleyStream.Core;

/// <summary>Finds blocked words in viewer text.</summary>
/// <remarks>
/// This only matches whole words, so it doesn't block words which contain another one. It ignores capitalization and
/// accents, and recognizes plurals, repeated letters, and numbers used as letters.
/// </remarks>
internal sealed class WordFilter
{
    private Regex[] BlockedPhrases = Array.Empty<Regex>();

    public WordFilter(IEnumerable<string?> blockedWords)
    {
        this.SetBlockedWords(blockedWords);
    }

    /// <summary>Replace the blocked words or phrases.</summary>
    public void SetBlockedWords(IEnumerable<string?> blockedWords)
    {
        this.BlockedPhrases = blockedWords
            .Select(word => Normalize(word ?? ""))
            .Where(phrase => !string.IsNullOrWhiteSpace(phrase))
            .Distinct()
            .Select(phrase => new Regex(GetPattern(phrase), RegexOptions.CultureInvariant))
            .ToArray();
    }

    public bool IsBlocked(string text)
    {
        string normalized = Normalize(text);
        string[] variants = { normalized, ReplaceNumbers(normalized, one: 'i'), ReplaceNumbers(normalized, one: 'l') };
        return this.BlockedPhrases.Any(phrase => variants.Any(phrase.IsMatch));
    }

    /// <summary>Get a pattern for a normalized phrase, where letters can be repeated and words can be plural.</summary>
    private static string GetPattern(string phrase)
    {
        IEnumerable<string> words = phrase
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => string.Concat(word.Select(c => char.IsDigit(c) ? $"{c}" : $"{c}+")) + "(?:e?s+)?");
        return $" {string.Join(' ', words)} ";
    }

    /// <summary>Replace numbers which look like letters, except in words which only have numbers.</summary>
    private static string ReplaceNumbers(string normalized, char one)
    {
        return string.Join(' ', normalized.Split(' ').Select(word => !word.Any(char.IsLetter) ? word : string.Concat(word.Select(c => c switch
        {
            '0' => 'o',
            '1' => one,
            '3' => 'e',
            '4' => 'a',
            '5' => 's',
            '7' => 't',
            _ => c
        }))));
    }

    /// <summary>Get the lowercase words without accents, each surrounded by single spaces.</summary>
    private static string Normalize(string text)
    {
        StringBuilder result = new(" ");
        foreach (char c in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c))
                result.Append(c);
            else if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                // "ñ" is a separate letter in Spanish, so keep it different from "n"
                if (c == '̃' && result[^1] == 'n')
                    result[^1] = 'ñ';
            }
            else if (result[^1] != ' ')
                result.Append(' ');
        }

        if (result[^1] != ' ')
            result.Append(' ');
        return result.ToString();
    }
}
