namespace OpenModbus.Domain.Connections;

/// <summary>A host name, an IPv4 address or an IPv6 address.</summary>
public sealed record ServerHost
{
    private ServerHost(string value) => Value = value;

    public string Value { get; }

    public static Result<ServerHost> Create(string? entered) =>
        string.IsNullOrWhiteSpace(entered) ? InputError.HostRequired : new ServerHost(entered.Trim());
}
