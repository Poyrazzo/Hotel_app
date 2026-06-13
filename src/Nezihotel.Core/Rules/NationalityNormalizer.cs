using System.Text.RegularExpressions;

namespace Nezihotel.Core.Rules;

public static partial class NationalityNormalizer
{
    /// <summary>Trims and normalises whitespace in a nationality string.</summary>
    public static string Normalize(string nationality)
    {
        var trimmed = nationality.Trim();
        return RepeatedWhitespaceRegex().Replace(trimmed, " ");
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex RepeatedWhitespaceRegex();
}
