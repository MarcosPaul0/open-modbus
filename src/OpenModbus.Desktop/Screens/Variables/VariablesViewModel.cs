using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Reading;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Variables;

/// <summary>The variables of the open connection, with the values that the observation brings.</summary>
internal sealed partial class VariablesViewModel : ObservableObject
{
    private readonly VariableObserver _observer;
    private readonly Func<ProfileId, Variable?, VariableEditorViewModel> _createEditor;
    private readonly Localizer _localizer;
    private ConnectionProfile? _connection;

    public VariablesViewModel(
        VariableObserver observer,
        Func<ProfileId, Variable?, VariableEditorViewModel> createEditor,
        OperationMessage message,
        Localizer localizer)
    {
        (_observer, _createEditor, Message, _localizer) = (observer, createEditor, message, localizer);
        var refresh = new PostedRefresh(ShowReadings);
        observer.Changed += (_, _) => refresh.Request();
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            foreach (var row in Rows)
            {
                row.Refresh();
            }
        };
    }

    /// <summary>The user wants to look for addresses in a one-off reading.</summary>
    public event EventHandler? ReadingRequested;

    public Texts Texts => _localizer.Texts;

    public OperationMessage Message { get; }

    /// <summary>Every variable of the connection, by name.</summary>
    public ObservableCollection<VariableRow> Rows { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasVariables))]
    public partial bool IsEmpty { get; private set; } = true;

    public bool HasVariables => !IsEmpty;

    /// <summary>The open modal, or null.</summary>
    [ObservableProperty]
    public partial VariableEditorViewModel? Editor { get; private set; }

    /// <summary>Starts over with the variables of a connection that was just opened.</summary>
    public void Open(ConnectionProfile connection)
    {
        Message.Clear();
        Rows.Clear();
        List(connection);
    }

    /// <summary>Ends when nothing is being written.</summary>
    public Task WhenIdleAsync() => Editor?.SaveCommand.ExecutionTask ?? Task.CompletedTask;

    // It is not disabled while the modal is open, because the modal covers it and returns the focus to it.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task NewAsync() => OpenEditorAsync(null);

    [RelayCommand]
    private void GoToReading() => ReadingRequested?.Invoke(this, EventArgs.Empty);

    private async Task OpenEditorAsync(Variable? variable)
    {
        if (Editor is not null)
        {
            return;
        }

        Message.Clear();
        var editor = _createEditor(_connection!.Id, variable);
        Editor = editor;
        var stored = await editor.Closed;

        // The table changes first, so that the modal knows whether what opened it is still there.
        if (stored is not null)
        {
            Apply(stored);
            Message.ShowSuccess(texts => texts.VariableSaved);
        }

        Editor = null;
    }

    /// <summary>Shows and observes what was just stored.</summary>
    private void Apply(ConnectionProfile connection)
    {
        _observer.Update(connection.Variables);
        List(connection);
    }

    /// <summary>Shows the variables by name. The row of a variable that is already there stays.</summary>
    private void List(ConnectionProfile connection)
    {
        _connection = connection;
        var rows = Rows.ToDictionary(row => row.Variable.Id);
        var ids = connection.Variables.Select(variable => variable.Id).ToHashSet();
        foreach (var gone in rows.Values.Where(row => !ids.Contains(row.Variable.Id)))
        {
            Rows.Remove(gone);
        }

        foreach (var (index, variable) in connection.Variables.Index())
        {
            if (!rows.TryGetValue(variable.Id, out var row))
            {
                row = new(variable, this);
                Rows.Insert(index, row);
            }
            else if (Rows.IndexOf(row) is var current && current != index)
            {
                Rows.Move(current, index);
            }

            row.Show(variable, _observer.ReadingOf(variable.Id));
        }

        IsEmpty = Rows.Count == 0;
    }

    private void ShowReadings()
    {
        foreach (var row in Rows)
        {
            row.Show(row.Variable, _observer.ReadingOf(row.Variable.Id));
        }
    }
}
