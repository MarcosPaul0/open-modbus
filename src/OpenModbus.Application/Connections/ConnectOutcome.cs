namespace OpenModbus.Application.Connections;

public abstract record ConnectOutcome
{
    private ConnectOutcome()
    {
    }

    public sealed record Opened(IModbusConnection Connection) : ConnectOutcome;

    public sealed record Failed(ConnectionFailure Failure) : ConnectOutcome;
}
