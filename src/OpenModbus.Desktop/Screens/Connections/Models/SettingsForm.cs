using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>What is typed about how to reach a device. Each kind of connection has its own fields.</summary>
internal abstract class SettingsForm : ObservableObject
{
    private readonly Localizer _localizer;

    /// <param name="settings">The stored ones that it starts from, or null for new ones.</param>
    protected SettingsForm(Localizer localizer, ConnectionSettings? settings)
    {
        _localizer = localizer;
        Unit = new(localizer, $"{settings?.Unit.Value ?? 1}");
        Timeout = new(localizer, $"{settings?.Timeout.Value ?? 1000}");
        localizer.PropertyChanged += (_, _) => TranslateAll();
    }

    public Texts Texts => _localizer.Texts;

    public InputField Unit { get; }

    public InputField Timeout { get; }

    /// <summary>The largest gap that a connection of this kind starts with.</summary>
    public abstract int DefaultGap { get; }

    /// <summary>Whether something typed would be lost with the form.</summary>
    public virtual bool IsChanged => Unit.IsChanged || Timeout.IsChanged;

    /// <summary>The settings, or null after marking every wrong field.</summary>
    public abstract ConnectionSettings? Create();

    protected ResponseTimeout? CreateTimeout() =>
        Timeout.Check(ResponseTimeout.Create(Timeout.Number), texts => texts.AcceptedRange(ResponseTimeout.Min, ResponseTimeout.Max));

    protected virtual void TranslateAll() => OnPropertyChanged(nameof(Texts));
}
