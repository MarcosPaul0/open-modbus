using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Localization;
using OpenModbus.Desktop.Screens.Connections;

namespace OpenModbus.Desktop.Shell;

internal sealed class MainWindowViewModel : ObservableObject
{
    private readonly Localizer _localizer;

    public MainWindowViewModel(ConnectionsViewModel connections, Localizer localizer)
    {
        (Connections, _localizer) = (connections, localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(SelectedLanguage));
        };
    }

    public string Title => "OpenModbus";

    public Texts Texts => _localizer.Texts;

    public ConnectionsViewModel Connections { get; }

    public bool CanClose => Connections.Profiles.CanClose;

    public Task<bool> PrepareToCloseAsync() => Connections.Profiles.PrepareToCloseAsync();

    public IReadOnlyList<LanguageOption> Languages { get; } =
    [
        new(Language.BrazilianPortuguese, "Português (Brasil)"),
        new(Language.English, "English"),
    ];

    public LanguageOption SelectedLanguage
    {
        get => Languages.Single(option => option.Language == _localizer.Language);
        set => _localizer.Language = value.Language;
    }
}
