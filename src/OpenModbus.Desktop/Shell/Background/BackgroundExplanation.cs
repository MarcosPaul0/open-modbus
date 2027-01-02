using OpenModbus.Application.Configuration;
using OpenModbus.Application.Notifications;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Shell;

/// <summary>Tells the user, only once on this computer, that the application goes on in the tray and how to end it.</summary>
internal sealed class BackgroundExplanation(Workspace workspace, NotificationSender sender, NotificationWriter writer, RememberToldBackground remember)
{
    private bool _isTelling;

    /// <summary>It counts as told only when the system accepted it. Otherwise it is tried the next time.</summary>
    public async Task TellAsync()
    {
        if (_isTelling || workspace.HasToldBackground)
        {
            return;
        }

        _isTelling = true;
        if (await sender.SendAsync(writer.WriteBackground) is null)
        {
            await remember.ExecuteAsync();
        }

        _isTelling = false;
    }
}
