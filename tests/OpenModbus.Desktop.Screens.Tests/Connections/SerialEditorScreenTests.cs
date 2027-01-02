using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class SerialEditorScreenTests
{
    private static readonly string[] _tcpFields = ["Host", "Port", "Unit", "Timeout"];
    private static readonly string[] _rtuFields = ["SerialPort", "Speed", "Parity", "DataBits", "StopBits", "RtuUnit", "RtuTimeout"];

    [AvaloniaFact(DisplayName = "RTU-01 RTU-04 RTU-06 a new connection offers TCP and RTU, starts with TCP, and shows only the fields and the initial values of the chosen type")]
    public void OffersTypes()
    {
        using var run = new ScreenRun();
        run.Pick("NewConnection");
        Assert.Equal((true, false), (IsChosen(run, "TypeTcp"), IsChosen(run, "TypeRtu")));
        Assert.All(_tcpFields, field => Assert.True(run.IsShown(field), field));
        Assert.All(_rtuFields, field => Assert.False(run.IsShown(field), field));

        run.Pick("TypeRtu");

        Assert.Equal((false, true), (IsChosen(run, "TypeTcp"), IsChosen(run, "TypeRtu")));
        Assert.All(_tcpFields, field => Assert.False(run.IsShown(field), field));
        Assert.All(_rtuFields, field => Assert.True(run.IsShown(field), field));
        Assert.Equal(["", "19200", "Even", "1", "1", "1000"], run.SerialForm.Select(text => text ?? ""));
        Assert.Equal(("8", false), (run.Find<TextBox>("DataBits").Text, run.Find<TextBox>("DataBits").IsEffectivelyEnabled));
    }

    [AvaloniaFact(DisplayName = "RTU-02 the list has the ports of the moment that it opens, a click takes one, and an empty list tells what to do")]
    public void ListsPorts()
    {
        using var run = new ScreenRun();
        run.Pick("NewConnection");
        run.Pick("TypeRtu");
        Assert.DoesNotContain(run.TextsIn("Editor"), text => text?.StartsWith("No serial port", StringComparison.Ordinal) == true);

        run.OpenPorts();
        Assert.Contains("No serial port was found. Connect the adapter, or type the name.", run.TextsIn("Editor"));
        run.ClosePorts();

        run.Ports.Names = ["/dev/ttyACM0", "/dev/ttyUSB0"];
        run.OpenPorts();
        Assert.Equal(["/dev/ttyACM0", "/dev/ttyUSB0"], run.Find<ComboBox>("SerialPort").Items);
        Assert.DoesNotContain(run.TextsIn("Editor"), text => text?.StartsWith("No serial port", StringComparison.Ordinal) == true);
        run.PickPort("/dev/ttyUSB0");

        Assert.Equal("/dev/ttyUSB0", run.PortBox.Text);
        Assert.Equal("/dev/ttyUSB0", run.Editor.Form.Rtu.Port.Text);
    }

    [AvaloniaFact(DisplayName = "RTU-03 a typed port stays when the list opens and changes, whether or not it is there")]
    public void KeepsTypedPort()
    {
        using var run = new ScreenRun();
        run.Pick("NewConnection");
        run.TypeSerial("/dev/ttyMINE");

        foreach (IReadOnlyList<string> names in new[] { ["/dev/ttyACM0", "/dev/ttyUSB0"], ["/dev/ttyMINE"], Array.Empty<string>() })
        {
            run.Ports.Names = names;
            run.OpenPorts();
            run.ClosePorts();
            Assert.Equal(("/dev/ttyMINE", "/dev/ttyMINE"), (run.PortBox.Text, run.Editor.Form.Rtu.Port.Text));
        }
    }

    [AvaloniaFact(DisplayName = "RTU-03 RTU-05 RTU-11 RTU-50 a serial connection is stored with every value, without the spaces around the port, and is there when the application opens again")]
    public async Task Stores()
    {
        using var folder = new TemporaryFolder();
        using (var first = new ScreenRun(folder: folder))
        {
            first.Pick("NewConnection");
            first.Type("EditName", "Meter");
            first.TypeSerial("  /dev/ttyUSB0 ");
            Assert.Equal([1200, 2400, 4800, 9600, 19200, 38400, 57600, 115200], first.Find<ComboBox>("Speed").Items.Cast<int>());
            Assert.Equal(["Even", "Odd", "None"], first.Editor.Form.Rtu.Parities.Select(parity => parity.Name));
            Assert.Equal([1, 2], first.Find<ComboBox>("StopBits").Items.Cast<int>());
            first.Choose("Speed", 3);
            first.Choose("Parity", 1);
            first.Choose("StopBits", 1);
            first.Type("RtuUnit", "247");
            first.Type("RtuTimeout", "300");
            await first.SaveAsync();
            Assert.Equal(["/dev/ttyUSB0 · 9600 8O2 · Unit ID 247"], first.TextsOf("RowServer"));
        }

        using var run = new ScreenRun(folder: folder);
        Assert.Equal(["/dev/ttyUSB0 · 9600 8O2 · Unit ID 247"], run.TextsOf("RowServer"));
        run.OpenEdit("Meter");
        Assert.True(IsChosen(run, "TypeRtu"));
        Assert.Equal(["/dev/ttyUSB0", "9600", "Odd", "2", "247", "300"], run.SerialForm);
        run.Pick("CancelEdit");
        Assert.False(run.IsEditing);
    }

    [AvaloniaTheory(DisplayName = "RTU-07 wrong serial values show the reason next to each field, store nothing and open no port")]
    [InlineData("en-US", "Save", " ", "0", "99", "Enter the name of a serial port", "From 1 to 247", "From 100 to 60000")]
    [InlineData("pt-BR", "Test", "", "248", "60001", "Informe o nome de uma porta serial", "De 1 a 247", "De 100 a 60000")]
    [InlineData("en-US", "Test", "", "1.5", "x", "Enter the name of a serial port", "From 1 to 247", "From 100 to 60000")]
    public async Task RefusesWrongFields(string language, string button, string port, string unit, string timeout, params string[] errors)
    {
        using var run = new ScreenRun(language);
        run.Pick("NewConnection");
        run.Type("EditName", "Meter");
        run.TypeSerial(port);
        run.Type("RtuUnit", unit);
        run.Type("RtuTimeout", timeout);

        await (button == "Save" ? run.SaveAsync() : run.TestAsync());

        Assert.True(run.IsEditing);
        Assert.Equal(errors, new[] { "SerialPort", "RtuUnit", "RtuTimeout" }.Select(run.ErrorOf));
        Assert.Empty(run.Stored);
        Assert.Equal(0, run.Connector.Attempts);
    }

    [AvaloniaFact(DisplayName = "RTU-08 a saved connection that changes its type keeps its name, its variables and its interval")]
    public async Task ChangesType()
    {
        using var run = new ScreenRun();
        run.OpenNew("Boiler");
        run.Type("Interval", "750");
        await run.SaveAsync();
        await run.StoreVariablesAsync(["Level", "Pump"]);
        var before = Assert.Single(run.Stored);

        run.OpenEdit("Boiler");
        run.TypeSerial("COM3");
        await run.SaveAsync();

        var after = Assert.Single(run.Stored);
        Assert.Equal("COM3", Assert.IsType<RtuSettings>(after.Settings).Line.Port.Value);
        Assert.Equal((before.Id, before.Name, 750), (after.Id, after.Name, after.Reading.Interval.Value));
        Assert.Equal(before.Variables, after.Variables);
    }

    [AvaloniaFact(DisplayName = "RTU-09 each type shows what was typed for it when the user returns to it")]
    public void KeepsBothTypes()
    {
        using var run = new ScreenRun();
        run.OpenNew("Boiler");
        run.Type("Unit", "250");
        run.Type("Timeout", "2500");
        var tcp = run.Form;
        run.TypeSerial("COM3");
        run.Choose("Speed", 0);
        run.Choose("Parity", 2);
        run.Type("RtuUnit", "9");
        string?[] serial = ["COM3", "1200", "None", "1", "9", "1000"];
        Assert.Equal(serial, run.SerialForm);

        run.Pick("TypeTcp");
        Assert.Equal(tcp, run.Form);
        run.Pick("TypeRtu");
        Assert.Equal(serial, run.SerialForm);
    }

    [AvaloniaFact(DisplayName = "RTU-10 the largest gap follows the type, until the user types another one")]
    public async Task GapFollowsType()
    {
        using var run = new ScreenRun();
        run.Pick("NewConnection");
        PickInSight(run, "Advanced");
        Assert.Equal("50", Gap(run));
        PickInSight(run, "TypeRtu");
        Assert.Equal("10", Gap(run));
        PickInSight(run, "TypeTcp");
        Assert.Equal("50", Gap(run));

        run.Type("LargestGap", "20");
        PickInSight(run, "TypeRtu");
        run.TypeSerial("COM3");
        Assert.Equal("20", Gap(run));
        run.Type("EditName", "Meter");
        await run.SaveAsync();

        run.OpenEdit("Meter");
        PickInSight(run, "Advanced");
        PickInSight(run, "TypeTcp");
        Assert.Equal("20", Gap(run));
    }

    [AvaloniaTheory(DisplayName = "RTU-10 a saved gap that is the default of its type follows another type, and any other stays")]
    [InlineData("10", "50")]
    [InlineData("50", "50")]
    [InlineData("0", "0")]
    public async Task SavedGapFollowsType(string saved, string shown)
    {
        using var run = new ScreenRun();
        run.Pick("NewConnection");
        run.Type("EditName", "Meter");
        run.TypeSerial("COM3");
        PickInSight(run, "Advanced");
        run.Type("LargestGap", saved);
        await run.SaveAsync();

        run.OpenEdit("Meter");
        PickInSight(run, "Advanced");
        Assert.Equal(saved, Gap(run));
        PickInSight(run, "TypeTcp");
        Assert.Equal(shown, Gap(run));
        PickInSight(run, "TypeRtu");
        Assert.Equal(saved, Gap(run));
    }

    [AvaloniaFact(DisplayName = "RTU-12 the serial fields and their messages follow a change of language, and what was chosen stays")]
    public async Task FollowsLanguage()
    {
        using var run = new ScreenRun("pt-BR");
        run.Pick("NewConnection");
        run.Pick("TypeRtu");
        run.Choose("Parity", 1);
        run.OpenPorts();
        run.ClosePorts();
        await run.TestAsync();
        Assert.Superset(
            new HashSet<string?> { "Tipo", "Porta serial", "Velocidade (bps)", "Paridade", "Ímpar", "Bits de dados", "Bits de parada", "Informe o nome de uma porta serial", "Nenhuma porta serial encontrada. Conecte o adaptador ou digite o nome." },
            run.TextsIn("Editor").ToHashSet());

        run.ChangeLanguage(Language.English);

        Assert.Superset(
            new HashSet<string?> { "Type", "Serial port", "Speed (bps)", "Parity", "Odd", "Data bits", "Stop bits", "Enter the name of a serial port", "No serial port was found. Connect the adapter, or type the name." },
            run.TextsIn("Editor").ToHashSet());
    }

    [AvaloniaFact(DisplayName = "RTU-09 what was typed for the type that is not shown is not lost without a question")]
    public async Task AsksBeforeDiscarding()
    {
        using var run = new ScreenRun();
        run.Pick("NewConnection");
        run.TypeSerial("COM3");
        run.Pick("TypeTcp");

        run.Pick("CancelEdit");

        Assert.True(run.IsAsking);
        await run.AnswerAsync("AnswerConfirm");
        Assert.False(run.IsEditing);
    }

    private static bool IsChosen(ScreenRun run, string type) => run.Find<RadioButton>(type).IsChecked == true;

    /// <summary>Scrolls to a control of the form, which the options below may have pushed away, and clicks it.</summary>
    private static void PickInSight(ScreenRun run, string name)
    {
        run.Find<Control>(name).BringIntoView();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        run.Pick(name);
    }

    private static string? Gap(ScreenRun run) => run.Find<TextBox>("LargestGap").Text;
}
