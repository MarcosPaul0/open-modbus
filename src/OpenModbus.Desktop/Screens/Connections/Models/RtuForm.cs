using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Connections;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Connections;

internal sealed partial class RtuForm : SettingsForm
{
    private const int UsualSpeed = 19200;

    private readonly ISerialPortList _ports;
    private readonly (int Speed, SerialParity Parity, int StopBits) _initial;

    public RtuForm(Localizer localizer, RtuSettings? settings, ISerialPortList ports)
        : base(localizer, settings)
    {
        _ports = ports;
        _initial = settings?.Line is { } line ? (line.Speed.Value, line.Parity, (int)line.StopBits) : (UsualSpeed, SerialParity.Even, (int)Domain.Connections.StopBits.One);
        Port = new(localizer, settings?.Line.Port.Value ?? "");
        Parities = [.. Enum.GetValues<SerialParity>().Select(parity => new LocalizedOption<SerialParity>(parity, localizer, texts => texts.ParityName(parity)))];
        Parity = Parities.First(option => option.Value == _initial.Parity);
        (Speed, StopBits) = (_initial.Speed, _initial.StopBits);
    }

    public InputField Port { get; }

    /// <summary>The ports that the computer had when the list was opened. Another one may be typed.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Ports { get; private set; } = [];

    /// <summary>What to do when the list has nothing to show, or null.</summary>
    public string? PortHint => _hasNoPort ? Texts.NoSerialPort : null;

    public IReadOnlyList<int> Speeds { get; } = [.. BaudRate.Accepted];

    public IReadOnlyList<LocalizedOption<SerialParity>> Parities { get; }

    public IReadOnlyList<int> StopBitOptions { get; } = [.. Enum.GetValues<StopBits>().Select(option => (int)option)];

    [ObservableProperty]
    public partial int Speed { get; set; }

    [ObservableProperty]
    public partial LocalizedOption<SerialParity> Parity { get; set; }

    [ObservableProperty]
    public partial int StopBits { get; set; }

    /// <summary>Nothing else is possible, so it is only told.</summary>
    public string DataBits { get; } = $"{SerialLine.DataBits}";

    public override int DefaultGap => RtuSettings.DefaultGap;

    public override bool IsChanged => base.IsChanged || Port.IsChanged || (Speed, Parity.Value, StopBits) != _initial;

    private bool _hasNoPort;

    public override ConnectionSettings? Create()
    {
        var port = Port.Check(SerialPortName.Create(Port.Text), texts => texts.SerialPortRequired);
        var unit = Unit.Check(RtuSettings.UnitOf(Unit.Number), texts => texts.AcceptedRange(RtuSettings.MinUnit, RtuSettings.MaxUnit));
        var timeout = CreateTimeout();
        return port is null || unit is null || timeout is null
            ? null
            : RtuSettings.Create(new(port, BaudRate.Create(Speed).Value!, Parity.Value, (StopBits)StopBits), unit, timeout).Value;
    }

    protected override void TranslateAll()
    {
        base.TranslateAll();
        OnPropertyChanged(nameof(PortHint));
    }

    /// <summary>Reads the ports again each time that the list opens, because a converter may have just been connected.</summary>
    [RelayCommand]
    private async Task FindPortsAsync(CancellationToken cancellationToken)
    {
        Ports = await _ports.FindAsync(cancellationToken);
        _hasNoPort = Ports.Count == 0;
        OnPropertyChanged(nameof(PortHint));
    }
}
