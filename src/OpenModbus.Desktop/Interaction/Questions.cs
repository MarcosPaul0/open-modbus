using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace OpenModbus.Desktop.Interaction;

/// <summary>Where a screen asks the user. The window shows the open question over everything else.</summary>
internal sealed partial class Questions : ObservableObject
{
    /// <summary>The open question, or null.</summary>
    [ObservableProperty]
    public partial Question? Current { get; private set; }

    public async Task<Answer> AskAsync(Question question)
    {
        if (Current is not null)
        {
            throw new InvalidOperationException("Another question is open, and it covers the window.");
        }

        Current = question;
        try
        {
            return await question.Answered;
        }
        finally
        {
            Current = null;
        }
    }

    /// <summary>Gives up the open question, if there is one, as if the user had. It ends after whoever asked went on.</summary>
    public async Task WithdrawAsync()
    {
        if (Current is not { } question)
        {
            return;
        }

        question.ReplyCommand.Execute(Answer.Cancel);

        // Whoever asked goes on with a higher priority than this one. Before that, a form still takes its own question
        // as open, and would give the same answer to whoever asks it to close.
        await Dispatcher.Yield(DispatcherPriority.Background);
    }
}
