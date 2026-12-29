using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using OpenModbus.Desktop.Interaction;

namespace OpenModbus.Desktop.Shell;

/// <summary>Takes the focus while the question is open, and gives it back.</summary>
internal sealed partial class QuestionDialog : UserControl
{
    private IInputElement? _focusedBefore;

    public QuestionDialog() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _focusedBefore = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);

        // An Enter pressed by habit must change nothing.
        AnswerCancel.Focus();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _focusedBefore?.Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape && DataContext is Question question)
        {
            question.ReplyCommand.Execute(Answer.Cancel);
            e.Handled = true;
        }
    }
}
