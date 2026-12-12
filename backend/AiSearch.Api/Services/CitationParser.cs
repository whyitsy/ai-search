using System.Globalization;
using System.Text.RegularExpressions;

namespace AiSearch.Api.Services;

/// <summary>Extracts the <c>[n]</c> citation markers an answer uses, in appearance order.</summary>
public static class CitationParser
{
    private static readonly Regex CitationPattern = new(
        @"\[(\d{1,3})\]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static IReadOnlyList<int> Extract(string? markdown)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return [];
        }

        var numbers = new List<int>();
        foreach (Match match in CitationPattern.Matches(markdown))
        {
            if (int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) &&
                !numbers.Contains(number))
            {
                numbers.Add(number);
            }
        }

        return numbers;
    }

    public static IReadOnlyList<int> ExtractValid(string? markdown, int citationCount) =>
        Extract(markdown)
            .Where(number => number >= 1 && number <= citationCount)
            .ToArray();
}
