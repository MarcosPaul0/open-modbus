using OpenModbus.Desktop.Shell;

namespace OpenModbus.Desktop.Tests;

/// <summary>For an application that runs inside the process of the tests, which must not end with it.</summary>
internal sealed class NoExitDeadline : IExitDeadline
{
    public void Start()
    {
    }
}
