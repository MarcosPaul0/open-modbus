namespace OpenModbus.Desktop.Screens.Variables;

/// <summary>The alerts that a variable belongs to.</summary>
/// <param name="Names">All of them, in one text.</param>
/// <param name="Active">The ones that are active now, or an empty text.</param>
internal sealed record VariableAlerts(BellState Bell, string Names, string Active)
{
    public static VariableAlerts None { get; } = new(BellState.None, "", "");
}
