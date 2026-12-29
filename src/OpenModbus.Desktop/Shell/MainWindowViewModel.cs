using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Application.Configuration;
using OpenModbus.Desktop.Localization;
using OpenModbus.Desktop.Screens.Connections;

namespace OpenModbus.Desktop.Shell;

internal sealed class MainWindowViewModel : ObservableObject
{
    private readonly Workspace _workspace;
    private readonly Localizer _localizer;
    private Task _rememberLanguage = Task.CompletedTask;

    public MainWindowViewModel(ConnectionsViewModel connections, Workspace workspace, Localizer localizer)
    {
        (Connections, _workspace, _localizer) = (connections, workspace, localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(SelectedLanguage));
        };
    }

    public string Title => "OpenModbus";

    public Texts Texts => _localizer.Texts;

    public ConnectionsViewModel Connections { get; }

    public bool CanClose => Connections.Profiles.CanClose && _rememberLanguage.IsCompleted;

    public async Task<bool> PrepareToCloseAsync()
    {
        await _rememberLanguage;
        return await Connections.Profiles.PrepareToCloseAsync();
    }

    public Task WhenLanguageIsStoredAsync() => _rememberLanguage;

    private async Task RememberAsync(Language language)
    {
        if (await _workspace.SetLanguageAsync(language) is { } failure)
        {
            Connections.Message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));
        }
    }

    public IReadOnlyList<LanguageOption> Languages { get; } =
    [
        new(Language.BrazilianPortuguese, "Português (Brasil)"),
        new(Language.English, "English"),
    ];

    public LanguageOption SelectedLanguage
    {
        get => Languages.Single(option => option.Language == _localizer.Language);
        set
        {
            if (value.Language != _localizer.Language)
            {
                _localizer.Language = value.Language;
                _rememberLanguage = RememberAsync(value.Language);
            }
        }
    }
}
