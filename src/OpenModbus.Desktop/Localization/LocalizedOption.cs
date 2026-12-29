using CommunityToolkit.Mvvm.ComponentModel;

namespace OpenModbus.Desktop.Localization;

/// <summary>An item of a selector whose name follows the language, so that the selection survives a change.</summary>
internal abstract class LocalizedOption : ObservableObject
{
    private readonly Localizer _localizer;
    private readonly Func<Texts, string> _name;

    protected LocalizedOption(Localizer localizer, Func<Texts, string> name)
    {
        (_localizer, _name) = (localizer, name);
        localizer.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Name));
    }

    public string Name => _name(_localizer.Texts);
}

internal sealed class LocalizedOption<T>(T value, Localizer localizer, Func<Texts, string> name) : LocalizedOption(localizer, name)
{
    public T Value { get; } = value;
}
