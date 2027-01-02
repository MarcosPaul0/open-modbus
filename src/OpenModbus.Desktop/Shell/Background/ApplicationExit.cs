using System.ComponentModel;
using Avalonia.Threading;
using OpenModbus.Desktop.Interaction;

namespace OpenModbus.Desktop.Shell;

/// <summary>The only way out of the application, because closing the window does not end it.</summary>
internal sealed class ApplicationExit
{
    private readonly MainWindowViewModel _shown;
    private readonly WindowPresence _presence;
    private readonly SingleInstance _instance;
    private readonly IExitDeadline _deadline;
    private bool _isAsking;
    private int _hasBegun;

    public ApplicationExit(MainWindowViewModel shown, WindowPresence presence, SingleInstance instance, ExitRequest request, IExitDeadline deadline)
    {
        (_shown, _presence, _instance, _deadline) = (shown, presence, instance, deadline);
        request.Asked += (_, _) => _ = ExitAsync();
    }

    /// <summary>Nothing runs any more, and the process may end.</summary>
    public event EventHandler? Ended;

    /// <summary>Ends the application, after what is being written and after the user gives up what was typed.</summary>
    public async Task ExitAsync()
    {
        if (_isAsking)
        {
            _presence.Show();
            return;
        }

        _isAsking = true;
        try
        {
            if (!await MayEndAsync())
            {
                return;
            }
        }
        finally
        {
            _isAsking = false;
        }

        await EndAsync();
    }

    /// <summary>Ends the application without a question, because the system is waiting. It may come from any thread.</summary>
    public void EndNow()
    {
        if (!Begin())
        {
            return;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            _ = StopAsync();
        }
        else
        {
            Dispatcher.UIThread.Post(() => _ = StopAsync());
        }
    }

    private async Task<bool> MayEndAsync()
    {
        _shown.Questions.PropertyChanged += OnQuestion;
        try
        {
            return await _shown.PrepareToExitAsync();
        }
        finally
        {
            _shown.Questions.PropertyChanged -= OnQuestion;
        }
    }

    /// <summary>The user must see what is asked, and the window may be hidden.</summary>
    private void OnQuestion(object? sender, PropertyChangedEventArgs e)
    {
        if (_shown.Questions.Current is not null)
        {
            _presence.Show();
        }
    }

    private Task EndAsync() => Begin() ? StopAsync() : Task.CompletedTask;

    /// <returns>Whether it is the first time.</returns>
    private bool Begin()
    {
        if (Interlocked.Exchange(ref _hasBegun, 1) != 0)
        {
            return false;
        }

        _deadline.Start();
        _instance.Stop();
        return true;
    }

    private async Task StopAsync()
    {
        try
        {
            await _shown.StopAsync();
        }
        catch (Exception)
        {
            // Whatever could not be stopped ends with the process, which must not stay because of it.
        }

        _presence.End();
        Ended?.Invoke(this, EventArgs.Empty);
    }
}
