using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Connections;

internal sealed class TcpForm(Localizer localizer, TcpSettings? settings) : SettingsForm(localizer, settings)
{
    public InputField Host { get; } = new(localizer, settings?.Endpoint.Host.Value ?? "");

    public InputField Port { get; } = new(localizer, $"{settings?.Endpoint.Port.Value ?? 502}");

    public override int DefaultGap => TcpSettings.DefaultGap;

    public override bool IsChanged => base.IsChanged || Host.IsChanged || Port.IsChanged;

    public override ConnectionSettings? Create()
    {
        var host = Host.Check(ServerHost.Create(Host.Text), texts => texts.HostRequired);
        var port = Port.Check(TcpPort.Create(Port.Number), texts => texts.AcceptedRange(TcpPort.Min, TcpPort.Max));
        var unit = Unit.Check(UnitId.Create(Unit.Number), texts => texts.AcceptedRange(UnitId.Min, UnitId.Max));
        var timeout = CreateTimeout();
        return host is null || port is null || unit is null || timeout is null
            ? null
            : new TcpSettings(new TcpEndpoint(host, port), unit, timeout);
    }
}
