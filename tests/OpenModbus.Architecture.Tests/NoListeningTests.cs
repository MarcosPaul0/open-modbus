using System.Text.RegularExpressions;

namespace OpenModbus.Architecture.Tests;

public sealed partial class NoListeningTests
{
    [Fact(DisplayName = "TCP-14 no source file listens on a network port")]
    public void SourceNeverListens()
    {
        var files = Repository.SourceFiles("src", "*.cs").ToList();

        Assert.NotEmpty(files);
        Violations.AssertNone(files.Where(path => Listens(File.ReadAllText(path))).Select(path => Path.GetRelativePath(Repository.Root, path)));
    }

    [Theory(DisplayName = "TCP-14 code that listens on a network port is detected")]
    [InlineData("var listener = new TcpListener(IPAddress.Any, 502);")]
    [InlineData("var listener = TcpListener.Create(502);")]
    [InlineData("var server = new ModbusTcpServer();")]
    [InlineData("var server = new ModbusRtuServer(1);")]
    [InlineData("var http = new HttpListener();")]
    [InlineData("var udp = new UdpClient(502);")]
    [InlineData("socket.Bind(endpoint);")]
    [InlineData("socket.Listen();")]
    public void ListeningIsDetected(string code) => Assert.True(Listens(code));

    [Fact(DisplayName = "TCP-14 code that only connects is accepted")]
    public void ConnectingIsAccepted() => Assert.False(Listens("await new TcpClient().ConnectAsync(host, port, token);"));

    [Fact(DisplayName = "TCP-36 the simulator is outside src and no project of src refers to it")]
    public void SimulatorStaysOutOfProduct()
    {
        const string Simulator = "OpenModbus.Simulator";
        var product = Repository.Projects("src").Select(path => Path.GetFileNameWithoutExtension(path)).ToList();

        Assert.Contains(Simulator, Repository.Projects("tests").Select(path => Path.GetFileNameWithoutExtension(path)));
        Assert.DoesNotContain(Simulator, product);
        Assert.All(product, project => Assert.DoesNotContain(Simulator, Repository.Evaluated[project].ProjectReferences));
        Assert.DoesNotContain(Repository.SourceFiles("src", "*.cs"), path => File.ReadAllText(path).Contains(Simulator, StringComparison.Ordinal));
    }

    private static bool Listens(string code) => Listening().IsMatch(code);

    [GeneratedRegex(@"\b(TcpListener|UdpClient|HttpListener|ModbusTcpServer|ModbusRtuServer)\b|\.(Bind|Listen)\(")]
    private static partial Regex Listening();
}
