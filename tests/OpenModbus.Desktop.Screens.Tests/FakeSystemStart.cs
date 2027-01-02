using OpenModbus.Application.Background;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>Plays the system that starts programs, so that no test changes the one of whoever runs it.</summary>
internal sealed class FakeSystemStart : ISystemStart
{
    public bool IsOn { get; set; }

    /// <summary>Whether it accepts no change.</summary>
    public bool Refuses { get; set; }

    public int Changes { get; private set; }

    public bool IsEnabled() => IsOn;

    public bool Set(bool isEnabled)
    {
        if (Refuses)
        {
            return false;
        }

        Changes++;
        IsOn = isEnabled;
        return true;
    }
}
