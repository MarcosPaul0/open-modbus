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
}
