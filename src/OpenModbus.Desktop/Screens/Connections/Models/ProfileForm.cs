using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>What is typed about a connection.</summary>
internal sealed partial class ProfileForm : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly bool _wasGrouped;

    /// <param name="connection">The stored connection that it starts from, or null for a new one.</param>
    public ProfileForm(Localizer localizer, ConnectionProfile? connection)
    {
        _localizer = localizer;
        var settings = connection?.Settings as TcpSettings;
        var (interval, grouping) = connection?.Reading ?? ReadingOptions.Default;
        Name = new(localizer, connection?.Name.Value ?? "");
        Host = new(localizer, settings?.Endpoint.Host.Value ?? "");
        Port = new(localizer, $"{settings?.Endpoint.Port.Value ?? 502}");
        Unit = new(localizer, $"{settings?.Unit.Value ?? 1}");
        Timeout = new(localizer, $"{settings?.Timeout.Value ?? 1000}");
        Interval = new(localizer, $"{interval.Value}");
        IsGrouped = _wasGrouped = grouping.IsOn;
        LargestGap = new(localizer, $"{grouping.LargestGap}");
        MaxRegisters = new(localizer, $"{grouping.MaxRegisters}");
        MaxBits = new(localizer, $"{grouping.MaxBits}");
        localizer.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Texts));
    }

    public Texts Texts => _localizer.Texts;

    public InputField Name { get; }

    public InputField Host { get; }

    public InputField Port { get; }

    public InputField Unit { get; }

    public InputField Timeout { get; }

    /// <summary>How often a variable without an interval of its own is read.</summary>
    public InputField Interval { get; }

    /// <summary>Whether the options that few devices need are on screen.</summary>
    [ObservableProperty]
    public partial bool ShowsAdvanced { get; private set; }

    /// <summary>Whether neighboring variables are read together.</summary>
    [ObservableProperty]
    public partial bool IsGrouped { get; set; }

    public InputField LargestGap { get; }

    public InputField MaxRegisters { get; }

    public InputField MaxBits { get; }

    /// <summary>Whether something typed would be lost with the form.</summary>
    public bool IsChanged =>
        IsGrouped != _wasGrouped
        || new[] { Name, Host, Port, Unit, Timeout, Interval, LargestGap, MaxRegisters, MaxBits }.Any(typed => typed.IsChanged);

    public ProfileName? CreateName() => Name.Check(ProfileName.Create(Name.Text), texts => texts.NameLength(ProfileName.MaxLength));

    /// <summary>How to read the variables, or null after marking every wrong field, on screen.</summary>
    public ReadingOptions? CreateReading()
    {
        var interval = Interval.Check(ReadInterval.Create(Interval.Number), texts => texts.AcceptedRange(ReadInterval.Min, ReadInterval.Max));

        // Each field is checked with the others neutral, so that every wrong one is marked at once.
        var gap = LargestGap.Check(Grouping.Create(IsGrouped, LargestGap.Number, 1, 1), texts => texts.AcceptedRange(0, Grouping.MaxLargestGap));
        var registers = MaxRegisters.Check(Grouping.Create(IsGrouped, 0, MaxRegisters.Number, 1), texts => texts.AcceptedRange(1, ReadRange.MaxRegisters));
        var bits = MaxBits.Check(Grouping.Create(IsGrouped, 0, 1, MaxBits.Number), texts => texts.AcceptedRange(1, ReadRange.MaxBits));
        if (gap is null || registers is null || bits is null)
        {
            ShowsAdvanced = true;
            return null;
        }

        return interval is null ? null : new(interval, Grouping.Create(IsGrouped, gap.LargestGap, registers.MaxRegisters, bits.MaxBits).Value!);
    }

    /// <summary>Marks the limit that a variable of the connection does not fit in.</summary>
    public void RefuseLimit(Variable variable)
    {
        MaxRegisters.Refuse(texts => texts.VariableTooLarge(variable.Name.Value, variable.Range.Quantity));
        ShowsAdvanced = true;
    }

    public ConnectionSettings? CreateSettings()
    {
        var host = Host.Check(ServerHost.Create(Host.Text), texts => texts.HostRequired);
        var port = Port.Check(TcpPort.Create(Port.Number), texts => texts.AcceptedRange(TcpPort.Min, TcpPort.Max));
        var unit = Unit.Check(UnitId.Create(Unit.Number), texts => texts.AcceptedRange(UnitId.Min, UnitId.Max));
        var timeout = Timeout.Check(ResponseTimeout.Create(Timeout.Number), texts => texts.AcceptedRange(ResponseTimeout.Min, ResponseTimeout.Max));
        return host is null || port is null || unit is null || timeout is null
            ? null
            : new TcpSettings(new TcpEndpoint(host, port), unit, timeout);
    }

    [RelayCommand]
    private void ToggleAdvanced() => ShowsAdvanced = !ShowsAdvanced;
}
