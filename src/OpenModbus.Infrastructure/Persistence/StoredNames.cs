using System.Globalization;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>How the files write the choices and the numbers of the domain.</summary>
internal static class StoredNames
{
    // As text, no digit is lost on the way to the disk and back.
    public static string Text(decimal number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>The choice with that name, or null when none has it.</summary>
    public static T? KeyOf<T>(this IReadOnlyDictionary<T, string> names, string? name)
        where T : struct => names.Where(known => known.Value == name).Select(known => (T?)known.Key).SingleOrDefault();
}
