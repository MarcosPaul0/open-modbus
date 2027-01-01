namespace OpenModbus.Desktop.Screens.Variables;

/// <summary>How the bell of a variable looks.</summary>
internal enum BellState
{
    /// <summary>It belongs to no alert.</summary>
    None,

    /// <summary>All of its alerts are disabled.</summary>
    Dimmed,

    Normal,

    /// <summary>One of its alerts is active.</summary>
    Active,
}
