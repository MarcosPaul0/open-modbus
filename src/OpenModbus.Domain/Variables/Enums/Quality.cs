namespace OpenModbus.Domain.Variables;

/// <summary>How far the user can trust what a variable shows.</summary>
public enum Quality
{
    Good,

    /// <summary>It was read before the connection dropped.</summary>
    Stale,

    /// <summary>The device refused the last request.</summary>
    Error,
}
