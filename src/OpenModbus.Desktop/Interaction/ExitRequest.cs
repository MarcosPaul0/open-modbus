using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Interaction;

/// <summary>Where a screen asks to end the application, without knowing who ends it.</summary>
internal sealed partial class ExitRequest : ObservableObject
{
    private readonly Localizer _localizer;

    public ExitRequest(Localizer localizer)
    {
        _localizer = localizer;
        localizer.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Text));
    }

    public event EventHandler? Asked;

    public string Text => _localizer.Texts.Exit;

    [RelayCommand]
    private void Ask() => Asked?.Invoke(this, EventArgs.Empty);
}
