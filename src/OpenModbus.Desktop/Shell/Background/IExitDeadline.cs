namespace OpenModbus.Desktop.Shell;

/// <summary>Ends the process when its own way out does not.</summary>
internal interface IExitDeadline
{
    void Start();
}
