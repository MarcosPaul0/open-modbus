using System.Diagnostics;

namespace OpenModbus.Infrastructure.Tests.Notifications;

/// <summary>A private session bus, so that no test reaches the desktop of whoever runs it.</summary>
internal sealed class IsolatedBus : IDisposable
{
    private readonly Process _daemon;
    private bool _isOver;

    public IsolatedBus()
    {
        var config = Path.Combine(AppContext.BaseDirectory, "Notifications", "isolated-bus.conf");
        _daemon = Process.Start(new ProcessStartInfo("dbus-daemon", ["--nofork", "--print-address", $"--config-file={config}"])
        {
            RedirectStandardOutput = true,
        })!;
        Address = _daemon.StandardOutput.ReadLine() ?? throw new InvalidOperationException("dbus-daemon gave no address");
    }

    public string Address { get; }

    public void Dispose()
    {
        if (_isOver)
        {
            return;
        }

        _isOver = true;
        _daemon.Kill();
        _daemon.WaitForExit();
        _daemon.Dispose();
    }
}
