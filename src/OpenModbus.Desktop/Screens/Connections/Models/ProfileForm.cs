using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Connections;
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
    private readonly bool _wasRtu;

    // Whether the largest gap is a choice of the user, and not the default of the kind.
    private bool _hasOwnGap;
    private bool _isFollowing;

    /// <param name="connection">The stored connection that it starts from, or null for a new one.</param>
    public ProfileForm(Localizer localizer, ConnectionProfile? connection, ISerialPortList ports)
    {
        _localizer = localizer;
        var (interval, grouping) = connection?.Reading ?? ReadingOptions.Default;
        Name = new(localizer, connection?.Name.Value ?? "");
        Tcp = new(localizer, connection?.Settings as TcpSettings);
        Rtu = new(localizer, connection?.Settings as RtuSettings, ports);
        Interval = new(localizer, $"{interval.Value}");
        IsGrouped = _wasGrouped = grouping.IsOn;
        LargestGap = new(localizer, $"{grouping.LargestGap}");

        // The saved gap stays as it is while the form takes the saved kind.
        _hasOwnGap = true;
        IsRtu = _wasRtu = connection?.Settings is RtuSettings;
        _hasOwnGap = connection is not null && grouping.LargestGap != Chosen.DefaultGap;
        LargestGap.PropertyChanged += (_, change) => _hasOwnGap |= change.PropertyName == nameof(InputField.Text) && !_isFollowing;
        MaxRegisters = new(localizer, $"{grouping.MaxRegisters}");
        MaxBits = new(localizer, $"{grouping.MaxBits}");
        localizer.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Texts));
    }

    public Texts Texts => _localizer.Texts;

    public InputField Name { get; }

    /// <summary>What is typed for each kind stays there while the other one is chosen.</summary>
    public TcpForm Tcp { get; }

    public RtuForm Rtu { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTcp))]
    public partial bool IsRtu { get; set; }

    public bool IsTcp
    {
        get => !IsRtu;
        set => IsRtu = !value;
    }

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
        || IsRtu != _wasRtu
        || Tcp.IsChanged
        || Rtu.IsChanged
        || new[] { Name, Interval, LargestGap, MaxRegisters, MaxBits }.Any(typed => typed.IsChanged);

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

    /// <summary>The settings of the chosen kind, or null after marking every wrong field of it.</summary>
    public ConnectionSettings? CreateSettings() => Chosen.Create();

    private SettingsForm Chosen => IsRtu ? Rtu : Tcp;

    partial void OnIsRtuChanged(bool value)
    {
        if (!_hasOwnGap)
        {
            _isFollowing = true;
            LargestGap.Text = $"{Chosen.DefaultGap}";
            _isFollowing = false;
        }
    }

    [RelayCommand]
    private void ToggleAdvanced() => ShowsAdvanced = !ShowsAdvanced;
}
