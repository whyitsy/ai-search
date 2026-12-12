namespace AiSearch.Api.Services;

public static class LanguageDetector
{
    /// <summary>Cheap heuristic: any CJK ideograph means the query is Chinese for our purposes.</summary>
    public static string Detect(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "en";
        }

        foreach (var character in text)
        {
            if (IsCjk(character))
            {
                return "zh";
            }
        }

        return "en";
    }

    private static bool IsCjk(char character) =>
        character is >= '\u4E00' and <= '\u9FFF' or
        >= '\u3400' and <= '\u4DBF' or
        >= '\uF900' and <= '\uFAFF';
}
