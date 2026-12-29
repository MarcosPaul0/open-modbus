using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Configuration;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>The saved profiles and what the user does with them.</summary>
internal sealed partial class ProfilesViewModel : ObservableObject
{
    private readonly Workspace _workspace;
    private readonly OperationMessage _message;
    private readonly Localizer _localizer;

    public ProfilesViewModel(Workspace workspace, ProfileForm form, OperationMessage message, Localizer localizer)
    {
        (_workspace, Form, _message, _localizer) = (workspace, form, message, localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(NothingSelected));
        };
        form.Load(workspace.Selected);
    }

    public Texts Texts => _localizer.Texts;

    public ProfileForm Form { get; }

    public IReadOnlyList<ConnectionProfile> Profiles => _workspace.Profiles;

    public ConnectionProfile? Selected => Form.Profile;

    /// <summary>What the selector says while the form holds a new profile.</summary>
    public string NothingSelected => Profiles.Count == 0 ? Texts.NoProfileSaved : Texts.NewProfile;

    [RelayCommand]
    private async Task SaveAsync()
    {
        // Both run, so that every wrong field is marked at once.
        var (name, settings) = (Form.CreateName(), Form.CreateSettings());
        if (name is null || settings is null)
        {
            return;
        }

        if (await _workspace.SaveAsync(Form.Profile?.Id, name, settings) is SaveOutcome.Saved(var profile))
        {
            Form.Load(profile);
            Refresh();
            _message.ShowSuccess(texts => texts.ProfileSaved);
        }
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(Profiles));
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(NothingSelected));
    }
}
