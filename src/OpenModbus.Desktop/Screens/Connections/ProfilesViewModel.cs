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
    private bool _isListChanging;
    private Task _selection = Task.CompletedTask;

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

    /// <summary>The form now holds another profile, so what came from the previous one must go.</summary>
    public event EventHandler? Opened;

    public Texts Texts => _localizer.Texts;

    public ProfileForm Form { get; }

    public IReadOnlyList<ConnectionProfile> Profiles => _workspace.Profiles;

    public ConnectionProfile? Selected
    {
        get => _isListChanging ? null : Form.Profile;
        set
        {
            // The selector gives null for a moment when its list changes.
            if (value is not null && value.Id != Form.Profile?.Id)
            {
                _ = SelectAsync(value);
            }
        }
    }

    /// <summary>What the selector says while the form holds a new profile.</summary>
    public string NothingSelected => Profiles.Count == 0 ? Texts.NoProfileSaved : Texts.NewProfile;

    /// <summary>Whether a test or a read is running. The profiles must not change under it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAct))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(NewCommand))]
    public partial bool IsDeviceBusy { get; set; }

    /// <summary>Whether an action on the profiles is running.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAct))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(NewCommand))]
    public partial bool IsBusy { get; private set; }

    public bool CanAct => !IsDeviceBusy && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task SaveAsync() => await RunAsync(async () =>
    {
        // Both run, so that every wrong field is marked at once.
        var (name, settings) = (Form.CreateName(), Form.CreateSettings());
        if (name is null || settings is null)
        {
            return;
        }

        var typed = Form.Typed();
        switch (await _workspace.SaveAsync(Form.Profile?.Id, name, settings))
        {
            case SaveOutcome.Saved(var profile):
                Form.Accept(profile, typed);
                Refresh();
                _message.ShowSuccess(texts => texts.ProfileSaved);
                break;
            case SaveOutcome.NameInUse:
                Form.Name.Refuse(texts => texts.NameInUse);
                break;
        }
    });

    [RelayCommand(CanExecute = nameof(CanAct))]
    private void New() => Open(null);

    private async Task SelectAsync(ConnectionProfile profile)
    {
        Open(profile);
        await (_selection = _workspace.SelectAsync(profile));
    }

    /// <summary>Ends when the last selection is stored. The user does not wait for it.</summary>
    public Task WhenWrittenAsync() => _selection;

    private void Open(ConnectionProfile? profile)
    {
        Form.Load(profile);
        Refresh();
        Opened?.Invoke(this, EventArgs.Empty);
    }

    private async Task RunAsync(Func<Task> action)
    {
        _message.Clear();
        IsBusy = true;
        try
        {
            await action();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Refresh()
    {
        // The selector loses an item that leaves its list, and ignores the next one unless it was told so before.
        _isListChanging = true;
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(Profiles));
        _isListChanging = false;
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(NothingSelected));
    }
}
