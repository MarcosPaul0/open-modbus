namespace OpenModbus.Desktop.Components.Ui;

/// <summary>How good a state is. Each one has its own color and icon.</summary>
internal enum BadgeTone
{
    /// <summary>Neither good nor bad.</summary>
    Neutral,
    Success,
    Warning,
    Error,

    /// <summary>It asks for attention, which is no failure.</summary>
    Alert,
}
