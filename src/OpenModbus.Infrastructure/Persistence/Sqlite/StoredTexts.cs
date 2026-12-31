using System.Globalization;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>How the database writes what is neither a number nor a text of the user.</summary>
internal static class StoredTexts
{
    private const string Portuguese = "pt-BR";
    private const string English = "en-US";

    public static Language LanguageOf(string stored) => stored switch
    {
        Portuguese => Language.BrazilianPortuguese,
        English => Language.English,
        _ => throw new FormatException($"Unknown language: {stored}"),
    };

    public static string? Of(Language? language) => language switch
    {
        null => null,
        Language.BrazilianPortuguese => Portuguese,
        Language.English => English,
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };

    public static string? Of(ProfileId? id) => id?.Value.ToString("D", CultureInfo.InvariantCulture);

    public static string Of(VariableId id) => id.Value.ToString("D", CultureInfo.InvariantCulture);

    /// <summary>A moment in UTC, whatever the zone that it comes in.</summary>
    public static string? Of(DateTimeOffset? moment) => moment?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    public static DateTimeOffset? MomentOf(string? stored) => stored is null ? null : DateTimeOffset.ParseExact(stored, "O", CultureInfo.InvariantCulture);

    public static string Of(AlertId id) => id.Value.ToString("D", CultureInfo.InvariantCulture);
}
