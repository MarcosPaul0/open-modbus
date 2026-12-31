namespace OpenModbus.Infrastructure.Modbus;

/// <summary>Where the bytes of a connection go through.</summary>
internal interface IChannel : IDisposable
{
    Stream Stream { get; }

    /// <summary>True when bytes arrived that no request asked for, and the channel must not be used again.</summary>
    bool HasUnexpectedData { get; }
}
