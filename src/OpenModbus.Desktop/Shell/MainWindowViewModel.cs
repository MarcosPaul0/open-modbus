using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Application.Configuration;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Desktop.Screens.Connections;
using OpenModbus.Desktop.Screens.Reading;

namespace OpenModbus.Desktop.Shell;

internal sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly Workspace _workspace;
    private readonly Localizer _localizer;
    private Task _rememberLanguage = Task.CompletedTask;

    public MainWindowViewModel(ConnectionsViewModel connections, ReadingViewModel reading, Questions questions, Workspace workspace, Localizer localizer)
    {
        (Connections, Reading, Questions, _workspace, _localizer) = (connections, reading, questions, workspace, localizer);
        Screen = connections;
        connections.Connected += (_, connection) =>
        {
            reading.Open(connection);
            Screen = reading;
        };
        reading.Left += (_, _) => Screen = connections;
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(SelectedLanguage));
        };
    }

    public string Title => "OpenModbus";

    public Texts Texts => _localizer.Texts;

    public ConnectionsViewModel Connections { get; }

    public ReadingViewModel Reading { get; }

    public Questions Questions { get; }

    /// <summary>What the window shows. The screens do not know each other.</summary>
    [ObservableProperty]
    public partial object Screen { get; private set; }

    public bool CanClose => Questions.Current is null && Connections.Profiles.CanClose && _rememberLanguage.IsCompleted;

    public async Task<bool> PrepareToCloseAsync()
    {
        if (Questions.Current is not null)
        {
            return false;
        }

        await _rememberLanguage;
        return await Connections.Profiles.PrepareToCloseAsync();
    }

    public Task WhenLanguageIsStoredAsync() => _rememberLanguage;

    private async Task RememberAsync(Language language)
    {
        if (await _workspace.SetLanguageAsync(language) is { } failure)
        {
            var message = Screen == Reading ? Reading.Message : Connections.Message;
            message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));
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
