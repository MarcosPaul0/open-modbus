using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>A decision that only the user can take, before an action goes on.</summary>
internal sealed partial class Question(
    Localizer localizer,
    Func<Texts, string> title,
    Func<Texts, string> text,
    Func<Texts, string> confirm,
    bool canDiscard,
    ButtonVariant confirmVariant = ButtonVariant.Default) : ObservableObject
{
    private readonly TaskCompletionSource<Answer> _answer = new();

    public Texts Texts => localizer.Texts;

    public string Title => title(Texts);

    public string Text => text(Texts);

    public string Confirm => confirm(Texts);

    public ButtonVariant ConfirmVariant => confirmVariant;

    public bool CanDiscard => canDiscard;

    public Task<Answer> Answered => _answer.Task;

    [RelayCommand]
    private void Reply(Answer answer) => _answer.TrySetResult(answer);
}
