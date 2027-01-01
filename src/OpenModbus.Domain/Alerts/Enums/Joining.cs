namespace OpenModbus.Domain.Alerts;

/// <summary>How several results make one.</summary>
public enum Joining
{
    /// <summary>AND: true when every part is.</summary>
    All,

    /// <summary>OR: true when at least one part is.</summary>
    Any,
}
