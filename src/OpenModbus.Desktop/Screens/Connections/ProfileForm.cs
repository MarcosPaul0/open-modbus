using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>What is typed about a connection.</summary>
/// <param name="connection">The stored connection that it starts from, or null for a new one.</param>
internal sealed class ProfileForm(Localizer localizer, ConnectionProfile? connection)
{
    public InputField Name { get; } = new(localizer, connection?.Name.Value ?? "");

    public InputField Host { get; } = new(localizer, connection?.Settings.Endpoint.Host.Value ?? "");

    public InputField Port { get; } = new(localizer, $"{connection?.Settings.Endpoint.Port.Value ?? 502}");

    public InputField Unit { get; } = new(localizer, $"{connection?.Settings.Unit.Value ?? 1}");

    public InputField Timeout { get; } = new(localizer, $"{connection?.Settings.Timeout.Value ?? 1000}");

    /// <summary>How often a variable without an interval of its own is read.</summary>
    public InputField Interval { get; } = new(localizer, $"{(connection?.Reading ?? ReadingOptions.Default).Interval.Value}");

    /// <summary>Whether something typed would be lost with the form.</summary>
    public bool IsChanged => new[] { Name, Host, Port, Unit, Timeout, Interval }.Any(typed => typed.IsChanged);

    public ProfileName? CreateName() => Name.Check(ProfileName.Create(Name.Text), texts => texts.NameLength(ProfileName.MaxLength));

    public ReadingOptions? CreateReading() =>
        Interval.Check(ReadInterval.Create(Interval.Number), texts => texts.AcceptedRange(ReadInterval.Min, ReadInterval.Max)) is { } interval
            ? (connection?.Reading ?? ReadingOptions.Default) with { Interval = interval }
            : null;

    public TcpSettings? CreateSettings()
    {
        var host = Host.Check(ServerHost.Create(Host.Text), texts => texts.HostRequired);
        var port = Port.Check(TcpPort.Create(Port.Number), texts => texts.AcceptedRange(TcpPort.Min, TcpPort.Max));
        var unit = Unit.Check(UnitId.Create(Unit.Number), texts => texts.AcceptedRange(UnitId.Min, UnitId.Max));
        var timeout = Timeout.Check(ResponseTimeout.Create(Timeout.Number), texts => texts.AcceptedRange(ResponseTimeout.Min, ResponseTimeout.Max));
        return host is null || port is null || unit is null || timeout is null
            ? null
            : new TcpSettings(new TcpEndpoint(host, port), unit, timeout);
    }
}
