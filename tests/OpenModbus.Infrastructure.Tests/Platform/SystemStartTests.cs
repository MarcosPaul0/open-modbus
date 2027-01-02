using System.Xml.Linq;
using OpenModbus.Application.Background;
using OpenModbus.Infrastructure.Platform;
using OpenModbus.Infrastructure.Tests.Persistence;

namespace OpenModbus.Infrastructure.Tests.Platform;

public sealed class SystemStartTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    // The system creates it only for the first program.
    private string Folder => Path.Combine(_folder.Path, "autostart");

    private string Entry => Path.Combine(Folder, "openmodbus.desktop");

    private string Agent => Path.Combine(Folder, "openmodbus.plist");

    public void Dispose() => _folder.Dispose();

    [Theory(DisplayName = "REL-07 the program that starts with the session is the installed one, and for an AppImage its file and not the folder it runs from")]
    [InlineData(null, "/usr/lib/openmodbus/OpenModbus.Desktop", "/usr/lib/openmodbus/OpenModbus.Desktop")]
    [InlineData("", "/usr/lib/openmodbus/OpenModbus.Desktop", "/usr/lib/openmodbus/OpenModbus.Desktop")]
    [InlineData("/home/ana/OpenModbus.AppImage", "/tmp/.mount_Open/usr/lib/openmodbus/OpenModbus.Desktop", "/home/ana/OpenModbus.AppImage")]
    public void StartsInstalledProgram(string? image, string running, string expected)
    {
        Assert.True(DesktopEntry.In(Folder, SystemStarts.InstalledProgram(image, running)).Set(true));

        Assert.Contains($"Exec=\"{expected}\" {StartArguments.BySystem}", File.ReadAllLines(Entry));
    }

    [Theory(DisplayName = "BACK-40 BACK-41 the start is off until it is turned on, and turning it off removes the registration, and nothing else")]
    [InlineData(true)]
    [InlineData(false)]
    public void TurnsOnAndOff(bool isLinux)
    {
        var start = isLinux ? DesktopEntry.In(Folder, "/opt/OpenModbus") : LaunchAgent.In(Folder, "/opt/OpenModbus");
        Assert.False(start.IsEnabled());
        Assert.True(start.Set(false));
        Assert.False(Directory.Exists(Folder));

        Assert.True(start.Set(true));
        Assert.True(start.IsEnabled());
        Assert.Equal([isLinux ? Entry : Agent], Directory.GetFiles(Folder));
        var other = Path.Combine(Folder, "other");
        File.WriteAllText(other, "");

        Assert.True(start.Set(false));
        Assert.False(start.IsEnabled());
        Assert.Equal([other], Directory.GetFiles(Folder));
    }

    [Theory(DisplayName = "BACK-41 Linux starts this program, whatever its path has, with the argument of a start by the system")]
    [InlineData("/opt/OpenModbus", """Exec="/opt/OpenModbus" --started-by-system""")]
    [InlineData("/home/ana maria/100% $a`b\"c\\d", """Exec="/home/ana maria/100%% \\$a\\`b\\"c\\\\d" --started-by-system""")]
    public void QuotesPath(string program, string command)
    {
        var start = DesktopEntry.In(Folder, program);
        start.Set(true);

        Assert.Contains(command, File.ReadAllLines(Entry));
        Assert.True(start.IsEnabled());
    }

    [Theory(DisplayName = "BACK-41 a registration that the desktop turned off or that starts another program is off, and turning it on repairs it")]
    [InlineData("X-GNOME-Autostart-enabled=true", "X-GNOME-Autostart-enabled=false")]
    [InlineData("X-GNOME-Autostart-enabled=true", "Hidden=true")]
    [InlineData("/opt/OpenModbus", "/old/OpenModbus")]
    public void FollowsDesktop(string before, string after)
    {
        var start = DesktopEntry.In(Folder, "/opt/OpenModbus");
        start.Set(true);
        File.WriteAllText(Entry, File.ReadAllText(Entry).Replace(before, after, StringComparison.Ordinal));
        Assert.False(start.IsEnabled());

        Assert.True(start.Set(true));

        Assert.True(start.IsEnabled());
    }

    [Fact(DisplayName = "BACK-41 macOS starts this program at login, with the argument of a start by the system")]
    public void WritesLaunchAgent()
    {
        LaunchAgent.In(Folder, "/Applications/A & B <1>/OpenModbus").Set(true);

        // The name of the format would be looked for on the network.
        var list = XDocument.Parse(File.ReadAllText(Agent)).Root!.Element("dict")!;
        Assert.Equal(["/Applications/A & B <1>/OpenModbus", StartArguments.BySystem], list.Element("array")!.Elements("string").Select(text => text.Value));
        Assert.Equal(["Label", "ProgramArguments", "RunAtLoad"], list.Elements("key").Select(key => key.Value));
        Assert.Single(list.Elements("true"));
    }

    [Fact(DisplayName = "BACK-41 when the registration cannot be written or removed it is told, and the option stays as it is")]
    public void TellsFailure()
    {
        // A file where the folder should be.
        File.WriteAllText(Folder, "");
        var start = DesktopEntry.In(Folder, "/opt/OpenModbus");
        Assert.False(start.Set(true));
        Assert.False(start.IsEnabled());

        File.Delete(Folder);
        Assert.True(start.Set(true));
        Directory.CreateDirectory($"{Entry}.tmp");
        Assert.False(start.Set(true));
        Assert.True(start.IsEnabled());
    }
}
