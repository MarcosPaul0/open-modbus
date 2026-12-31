namespace OpenModbus.Infrastructure.Persistence;

/// <summary>The names that the files give to the choices of the domain.</summary>
internal static class StoredNames
{
    /// <summary>The choice with that name, or null when none has it.</summary>
    public static T? KeyOf<T>(this IReadOnlyDictionary<T, string> names, string? name)
        where T : struct => names.Where(known => known.Value == name).Select(known => (T?)known.Key).SingleOrDefault();
}
