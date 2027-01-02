using OpenModbus.Desktop.Shell;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>The real one would end the process of the tests.</summary>
internal sealed class FakeExitDeadline : IExitDeadline
{
    public int Starts { get; private set; }

    public void Start() => Starts++;
}
