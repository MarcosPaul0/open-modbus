namespace OpenModbus.Architecture.Tests;

internal static class Violations
{
    /// <summary>Fails with every violation in full; Assert.Empty cuts long names.</summary>
    public static void AssertNone(IEnumerable<string> violations)
    {
        var found = violations.ToList();
        Assert.True(found.Count == 0, string.Join(Environment.NewLine, found));
    }
}
