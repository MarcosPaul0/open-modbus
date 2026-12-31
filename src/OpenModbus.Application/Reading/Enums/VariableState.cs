namespace OpenModbus.Application.Reading;

/// <summary>Which variables of the list the user wants to see.</summary>
public enum VariableState
{
    All,
    Observed,

    /// <summary>Being read, and refused by the device or with a value out of date.</summary>
    WithProblem,
    Paused,
}
