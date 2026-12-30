namespace OpenModbus.Application.Connections;

public abstract record TestOutcome
{
    private TestOutcome()
    {
    }

    /// <summary>The device answered, with a value or by refusing the address.</summary>
    public sealed record Succeeded : TestOutcome;

    /// <summary>A gateway answered that it could not reach the device.</summary>
    public sealed record GatewayFailed(byte Code) : TestOutcome;

    /// <summary>The connection opened, but the device stayed silent.</summary>
    public sealed record NoAnswer : TestOutcome;

    public sealed record Failed(ConnectionFailure Failure) : TestOutcome;
}
