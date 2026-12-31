namespace OpenModbus.Domain.Reading;

/// <summary>Whether the device can keep up with the intervals.</summary>
public enum LoadLevel
{
    Fine,

    /// <summary>So little time is left that a slow answer delays the others.</summary>
    MayBeLate,

    /// <summary>The requests need more time than there is.</summary>
    Impossible,
}
