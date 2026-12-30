using System.Globalization;
using System.Text;

namespace OpenModbus.Domain;

/// <summary>What a text and a search for it have in common, however the user writes either one.</summary>
public static class SearchKey
{
    /// <summary>The text in capitals, without accents and without the spaces around it.</summary>
    public static string Of(string? text)
    {
        // Normalized first, because half of a surrogate pair would throw here.
        var letters = NameRules.Normalize(text).Normalize(NormalizationForm.FormD)
            .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark);
        return string.Concat(letters).ToUpperInvariant();
    }
}
