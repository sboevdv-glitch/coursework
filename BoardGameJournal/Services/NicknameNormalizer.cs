using System.Text.RegularExpressions;

namespace BoardGameJournal.Services;

/// <summary>Нормализация псевдонима игрока для проверки уникальности.</summary>
public static partial class NicknameNormalizer
{
    public static string Normalize(string? nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname))
        {
            return string.Empty;
        }

        var trimmed = nickname.Trim();
        var collapsed = WhitespaceRegex().Replace(trimmed, " ");
        return collapsed.ToLowerInvariant();
    }

    public static string Clean(string? nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname))
        {
            return string.Empty;
        }

        return WhitespaceRegex().Replace(nickname.Trim(), " ");
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
