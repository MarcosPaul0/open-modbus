using OpenModbus.Application.Configuration;

namespace OpenModbus.Desktop.Shell;

/// <summary>Decides where the application begins: a start by the user contacts no server, and one by the system goes on.</summary>
internal sealed class StartupConnection(Workspace workspace, MainWindowViewModel shown, RememberOpenConnection remember)
{
    public void Begin(bool isBySystem)
    {
        if (isBySystem && workspace.Profiles.FirstOrDefault(profile => profile.Id == workspace.LastOpen) is { } last)
        {
            shown.GoOnWith(last);
            return;
        }

        // It begins on the list, so nothing is open any more.
        _ = remember.ExecuteAsync(null);
    }
}
