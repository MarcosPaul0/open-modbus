using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Background;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Notifications;
using OpenModbus.Application.Reading;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Composition;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Desktop.Screens.Alerts;
using OpenModbus.Desktop.Screens.Alerts.Components;
using OpenModbus.Desktop.Screens.Connections;
using OpenModbus.Desktop.Screens.Connections.Components;
using OpenModbus.Desktop.Screens.Reading;
using OpenModbus.Desktop.Screens.Settings;
using OpenModbus.Desktop.Screens.Variables;
using OpenModbus.Desktop.Screens.Variables.Components;
using OpenModbus.Desktop.Shell;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>The real window over the real services and a simulated server, used through the mouse and the keyboard.</summary>
internal sealed class ScreenRun : IDisposable
{
    private readonly ServiceProvider _services;
    private readonly TemporaryFolder? _ownFolder;
    private readonly bool _ownServer;
    private readonly SemaphoreSlim _observed = new(0);
    private readonly TrayPresenter _presenter;

    /// <param name="systemLanguage">The language of the operating system. Tests must not depend on the real one.</param>
    /// <param name="folder">The configuration to open. Without one, the application opens for the first time.</param>
    /// <param name="server">Where the connections of that configuration go. Without one, this run has its own.</param>
    /// <param name="isBySystem">Whether the operating system starts the application, and not the user.</param>
    /// <param name="refusal">Why no connection opens from the beginning, or null when they do.</param>
    /// <param name="trayAnswered">Ends when the system tells whether there is a tray.</param>
    public ScreenRun(string systemLanguage = "en-US", TemporaryFolder? folder = null, SimulatedServer? server = null, bool isBySystem = false, bool hasTray = true, ConnectionFailure? refusal = null, Task? trayAnswered = null)
    {
        (Server, _ownServer) = (server ?? SimulatedServer.Start(), server is null);
        Tray.IsAvailable = hasTray;
        _ownFolder = folder is null ? new() : null;
        Folder = folder ?? _ownFolder!;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(systemLanguage);
        var services = CompositionRoot.CreateServices(Folder.Path).AddSingleton<TimeProvider>(Time).AddSingleton<IFilePicker>(Files).AddSingleton<IFolderOpener>(Folders).AddSingleton<ISerialPortList>(Ports).AddSingleton<INotificationService>(Notifications).AddSingleton<ITrayPresence>(Tray).AddSingleton<IExitDeadline>(Deadline).AddSingleton<ISystemStart>(SystemStart);
        var connector = services.Single(service => service.ServiceType == typeof(IModbusConnector)).ImplementationType!;
        services.AddSingleton(provider => new HeldConnector((IModbusConnector)ActivatorUtilities.CreateInstance(provider, connector)));
        services.AddSingleton<IModbusConnector>(provider => provider.GetRequiredService<HeldConnector>());
        _services = CompositionRoot.Build(services);
        Connector.Refusal = refusal;
        _services.GetRequiredService<LoadConfiguration>().ExecuteAsync(CancellationToken.None).GetAwaiter().GetResult();
        _services.GetRequiredService<AlertNotifier>();
        _services.GetRequiredService<NotificationClicks>();
        _services.GetRequiredService<VariableObserver>().Changed += (_, _) => _observed.Release();
        _services.GetRequiredService<SessionAlerts>().Changed += (_, _) => _observed.Release();
        _services.GetRequiredService<DeviceSession>().ConnectionChanged += (_, _) => _observed.Release();
        Reading.PropertyChanged += (_, _) => _observed.Release();
        Window = new MainWindow { DataContext = _services.GetRequiredService<MainWindowViewModel>() };
        _services.GetRequiredService<WindowPresence>().Attach(Window);
        _presenter = new(Avalonia.Application.Current!, Tray, _services.GetRequiredService<TrayMenu>());
        _services.GetRequiredService<ApplicationExit>().Ended += (_, _) =>
        {
            HasEnded = true;
            _observed.Release();
        };
        if (isBySystem)
        {
            _ = _services.GetRequiredService<WindowPresence>().BeginHiddenAsync(trayAnswered ?? Task.CompletedTask);
        }
        else
        {
            Window.Show();
        }

        _services.GetRequiredService<StartupConnection>().Begin(isBySystem);
    }

    public TemporaryFolder Folder { get; }

    public HeldConnector Connector => _services.GetRequiredService<HeldConnector>();

    public FakeFilePicker Files { get; } = new();

    public FakeFolderOpener Folders { get; } = new();

    public FakeSerialPorts Ports { get; } = new();

    public FakeNotificationService Notifications { get; } = new();

    public FakeTray Tray { get; } = new();

    public FakeExitDeadline Deadline { get; } = new();

    public FakeSystemStart SystemStart { get; } = new();

    public TrayIcon TrayIcon => _presenter.Icon;

    /// <summary>The items of the icon in the tray, from the top.</summary>
    public IReadOnlyList<NativeMenuItem> TrayItems => [.. TrayIcon.Menu!.Items.Cast<NativeMenuItem>()];

    /// <summary>Whether the application ended, in an orderly way.</summary>
    public bool HasEnded { get; private set; }

    public SessionAlerts Triggered => _services.GetRequiredService<SessionAlerts>();

    /// <summary>Stands still until a test advances it, so that a slow machine never causes a timeout.</summary>
    public ObservedTime Time { get; } = new();

    public SimulatedServer Server { get; }

    public MainWindow Window { get; }

    public ConnectionsViewModel ViewModel => _services.GetRequiredService<ConnectionsViewModel>();

    public ReadingViewModel Reading => _services.GetRequiredService<ReadingViewModel>();

    public OpenConnectionViewModel OpenConnection => _services.GetRequiredService<OpenConnectionViewModel>();

    public VariablesViewModel Variables => _services.GetRequiredService<VariablesViewModel>();

    public AlertsViewModel Alerts => _services.GetRequiredService<AlertsViewModel>();

    public SettingsViewModel Settings => _services.GetRequiredService<SettingsViewModel>();

    public Questions Questions => _services.GetRequiredService<Questions>();

    public IReadOnlyList<ReadRow> Rows => [.. Find<ListBox>("Rows").Items.Cast<ReadRow>()];

    public T Find<T>(string name)
        where T : Control => Window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    public bool IsShown(string name)
    {
        Dispatcher.UIThread.RunJobs();
        return Window.GetVisualDescendants().OfType<Control>().Any(control => control.Name == name && control.IsEffectivelyVisible);
    }

    /// <summary>The text of every visible control with that name, from top to bottom.</summary>
    public IReadOnlyList<string?> TextsOf(string name)
    {
        Dispatcher.UIThread.RunJobs();
        return [.. Window.GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.Name == name && text.IsEffectivelyVisible && !string.IsNullOrEmpty(text.Text))
            .OrderBy(text => text.TranslatePoint(default, Window)!.Value.Y)
            .Select(text => text.Text)];
    }

    /// <summary>Every visible text inside a control.</summary>
    public IReadOnlyList<string?> TextsIn(string name)
    {
        Dispatcher.UIThread.RunJobs();
        return [.. Find<Control>(name).GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text)];
    }

    /// <summary>The error shown next to a field, or null.</summary>
    public string? ErrorOf(string field)
    {
        Dispatcher.UIThread.RunJobs();
        var shown = Find<Control>(field).FindAncestorOfType<Field>()!.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "PART_Error");
        return shown.IsEffectivelyVisible ? shown.Text : null;
    }

    public void Type(string field, string text) => Type(Find<TextBox>(field), text);

    /// <summary>The part of the selector of serial ports where a name is typed.</summary>
    public TextBox PortBox => Find<ComboBox>("SerialPort").GetVisualDescendants().OfType<TextBox>().Single();

    /// <summary>Chooses the serial type and types the name of the port.</summary>
    public void TypeSerial(string port)
    {
        Click("TypeRtu");
        Dispatcher.UIThread.RunJobs();
        Type(PortBox, port);
    }

    /// <summary>Opens the list of serial ports with a click on its arrow.</summary>
    public void OpenPorts()
    {
        var selector = Find<ComboBox>("SerialPort");
        ClickAt(selector, selector.Bounds.Width - 16);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(Ports.Names.Count > 0, selector.IsDropDownOpen);
    }

    /// <summary>Closes the list of serial ports without a choice.</summary>
    public void ClosePorts()
    {
        if (Find<ComboBox>("SerialPort").IsDropDownOpen)
        {
            Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.False(Find<ComboBox>("SerialPort").IsDropDownOpen);
        Assert.True(IsEditing);
    }

    /// <summary>Clicks a port of the open list.</summary>
    public void PickPort(string name)
    {
        var item = Find<ComboBox>("SerialPort").ContainerFromItem(name)!;
        var popup = TopLevel.GetTopLevel(item)!;
        var center = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), popup)!.Value;
        popup.MouseDown(center, MouseButton.Left);
        popup.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    public void ChangeLanguage(Language language)
    {
        _services.GetRequiredService<Localizer>().Language = language;
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>What the open modal shows about a serial connection, from the port to the timeout.</summary>
    public IReadOnlyList<string?> SerialForm =>
    [
        PortBox.Text,
        $"{Find<ComboBox>("Speed").SelectedItem}",
        (Find<ComboBox>("Parity").SelectedItem as LocalizedOption)?.Name,
        $"{Find<ComboBox>("StopBits").SelectedItem}",
        Find<TextBox>("RtuUnit").Text,
        Find<TextBox>("RtuTimeout").Text,
    ];

    private void Type(TextBox box, string text)
    {
        box.Focus();
        box.SelectAll();
        Window.KeyPressQwerty(PhysicalKey.Backspace, RawInputModifiers.None);
        Window.KeyTextInput(text);
    }

    public void Click(string name)
    {
        Dispatcher.UIThread.RunJobs();
        Click(Find<Control>(name));
    }

    /// <summary>Scrolls to the control when it is out of sight, as the user has to, and clicks it.</summary>
    public void Click(Control control)
    {
        control.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        ClickAt(control, control.Bounds.Width / 2);
    }

    private void ClickAt(Control control, double x)
    {
        var center = control.TranslatePoint(new Point(x, control.Bounds.Height / 2), Window)!.Value;
        Window.MouseDown(center, MouseButton.Left);
        Window.MouseUp(center, MouseButton.Left);
    }

    /// <summary>Every control on screen with that name, from top to bottom.</summary>
    public IReadOnlyList<T> All<T>(string name)
        where T : Control
    {
        Dispatcher.UIThread.RunJobs();
        return [.. Window.GetVisualDescendants().OfType<T>()
            .Where(control => control.Name == name && control.IsEffectivelyVisible)
            .OrderBy(control => control.TranslatePoint(default, Window)!.Value.Y)];
    }

    /// <summary>Picks an item of a selector by its position, with the arrow keys.</summary>
    /// <param name="place">Which one of several selectors with that name, counted from the top.</param>
    public void Choose(string selector, int index, int place = 0)
    {
        var box = All<ComboBox>(selector)[place];
        box.Focus();
        while (box.SelectedIndex != index)
        {
            var before = box.SelectedIndex;
            Window.KeyPressQwerty(before < index ? PhysicalKey.ArrowDown : PhysicalKey.ArrowUp, RawInputModifiers.None);
            Assert.NotEqual(before, box.SelectedIndex);
        }
    }

    public void Choose(ModbusArea area) => Choose("Area", (int)area);

    public void PointToServer()
    {
        Type("Host", SimulatedServer.Host);
        Type("Port", $"{Server.Port}");
    }

    /// <summary>
    /// Opens a new connection to the simulated server, on the screen of the readings. The connection is stored
    /// without the modal, which has its own tests, because each click costs a drawing of the window.
    /// </summary>
    public async Task ConnectAsync(string unit = "1", string timeout = "1000", string name = "Boiler", ReadingOptions? reading = null)
    {
        var endpoint = new TcpEndpoint(ServerHost.Create(SimulatedServer.Host).Value!, TcpPort.Create(Server.Port).Value!);
        var settings = new TcpSettings(
            endpoint,
            UnitId.Create(int.Parse(unit, CultureInfo.InvariantCulture)).Value!,
            ResponseTimeout.Create(int.Parse(timeout, CultureInfo.InvariantCulture)).Value!);
        await StoreAsync(name, settings, reading ?? ReadingOptions.Default);
        await ConnectStoredAsync(name);
        ShowReading();
    }

    /// <summary>Stores a connection to a serial port at 19200 8E1, without typing it, and shows it on the list.</summary>
    public Task StoreSerialAsync(string port, string name = "Meter", int timeout = 60_000)
    {
        Time.SkipsSilence = true;
        var line = new SerialLine(SerialPortName.Create(port).Value!, BaudRate.Create(19200).Value!, SerialParity.Even, StopBits.One);
        return StoreAsync(name, RtuSettings.Create(line, UnitId.Create(1).Value!, ResponseTimeout.Create(timeout).Value!).Value!, ReadingOptions.Default);
    }

    private async Task StoreAsync(string name, ConnectionSettings settings, ReadingOptions reading)
    {
        Assert.IsType<SaveOutcome.Saved>(await _services.GetRequiredService<SaveProfile>().ExecuteAsync(null, ProfileName.Create(name).Value!, settings, reading));
        ViewModel.Refresh();
        Dispatcher.UIThread.RunJobs();
    }

    public void ShowReading() => Pick("ShowReading");

    public void ShowAlerts() => Pick("ShowAlerts");

    public void ShowVariables() => Pick("ShowVariables");

    /// <summary>Clicks the button that connects and waits for the result.</summary>
    public async Task ConnectStoredAsync(string name = "Boiler")
    {
        Click(InRow<Control>(name, "Connect"));
        await (ViewModel.ConnectCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not start a connection."));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Leaves the readings and answers the warning.</summary>
    public async Task LeaveAsync(string answer = "AnswerConfirm")
    {
        Click("Back");
        await AnswerAsync(answer);
    }

    /// <summary>What the window shows now.</summary>
    public bool ShowsVariables => Window.GetVisualDescendants().OfType<VariablesView>().Any();

    public bool ShowsReadings => Window.GetVisualDescendants().OfType<ReadingView>().Any();

    /// <summary>Sends a notification as an alert does, and waits for its end.</summary>
    public async Task SendNotificationAsync()
    {
        await _services.GetRequiredService<NotificationSender>().SendAsync(() => new("Pump on", "", IsAlert: true));
        Dispatcher.UIThread.RunJobs();
    }

    public void OpenSettings()
    {
        Click("Settings");
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Returns from the settings, which waits for the choice to be stored.</summary>
    public async Task LeaveSettingsAsync()
    {
        Click("Back");
        await (Settings.BackCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not leave the settings."));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Stops the reading that goes on, as the user has to, and starts another one, which goes on after its first answer.</summary>
    public async Task ReadAsync()
    {
        if (Reading.IsRunning)
        {
            await StopReadingAsync();
        }

        Click("Read");
        Assert.NotNull(Reading.ReadCommand.ExecutionTask);
        await UntilAnsweredAsync();
    }

    /// <summary>Waits for the first answer of a reading, or for its end.</summary>
    public Task UntilAnsweredAsync() => UntilAsync(() => !Reading.IsWaiting);

    /// <summary>Clicks Stop and waits for the end of the reading.</summary>
    public async Task StopReadingAsync()
    {
        Click("Stop");
        await Reading.ReadCommand.ExecutionTask!;
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Clicks a button whose request stays unanswered until the timeout.</summary>
    public async Task ClickAndTimeOutAsync(string button, int milliseconds)
    {
        Click(button);
        await Server.WaitForRequestsAsync(1, TestContext.Current.CancellationToken);
        Time.Advance(TimeSpan.FromMilliseconds(milliseconds));
        await (button == "Test" ? Editor.TestCommand : Reading.ReadCommand).ExecutionTask!;
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Clicks Save in the modal and waits for what follows it.</summary>
    public async Task SaveAsync()
    {
        var editor = Editor;
        Click("Save");
        await (editor.SaveCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not start a save."));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Opens the modal of a new connection and points it to the simulated server.</summary>
    public void OpenNew(string name = "")
    {
        Click("NewConnection");
        Dispatcher.UIThread.RunJobs();
        PointToServer();
        Type("EditName", name);
    }

    /// <summary>Opens the modal of a stored connection.</summary>
    public void OpenEdit(string name) => Pick("Edit", name);

    /// <summary>Stores one connection per name, each with its own Unit ID counted from 1.</summary>
    public async Task CreateAsync(params string[] names)
    {
        foreach (var (index, name) in names.Index())
        {
            OpenNew(name);
            Type("Unit", $"{index + 1}");
            await SaveAsync();
        }
    }

    /// <summary>Stores connections without typing them, for the tests that need many. The next change shows them.</summary>
    public async Task StoreAsync(IEnumerable<string> names)
    {
        var saveProfile = _services.GetRequiredService<SaveProfile>();
        var settings = new TcpSettings(new(ServerHost.Create("plc.local").Value!, TcpPort.Create(502).Value!), UnitId.Create(1).Value!, ResponseTimeout.Create(1000).Value!);
        foreach (var name in names)
        {
            await saveProfile.ExecuteAsync(null, ProfileName.Create(name).Value!, settings, ReadingOptions.Default);
        }
    }

    /// <summary>The connections as they are stored.</summary>
    public IReadOnlyList<ConnectionProfile> Stored => _services.GetRequiredService<Workspace>().Profiles;

    /// <summary>The connection that the next start by the system goes on with, or null.</summary>
    public ProfileId? LastOpen => _services.GetRequiredService<Workspace>().LastOpen;

    public bool HasToldBackground => _services.GetRequiredService<Workspace>().HasToldBackground;

    public bool IsMissingNotifications => _services.GetRequiredService<NotificationSender>().IsFailing;

    /// <summary>Stores variables in the only connection, each at its own address, without typing them. The next opening shows them.</summary>
    public async Task StoreVariablesAsync(IEnumerable<string> names)
    {
        foreach (var name in names)
        {
            await StoreVariableAsync(name, new Interpretation.Number(NumberType.UInt16), isObserved: true, address: 1 + Stored[0].Variables.Count);
        }
    }

    /// <summary>Stores a text in the only connection without typing it.</summary>
    public Task StoreTextAsync(string name, int registers, bool isObserved, int? interval = null) =>
        StoreVariableAsync(name, new Interpretation.Text(TextLength.Create(registers).Value!, SwapsBytes: false), isObserved, interval);

    /// <summary>Stores a number of one register in the only connection without typing it.</summary>
    public Task StoreNumberAsync(string name, int address, string unit = "", int? decimals = null, decimal scale = 1) =>
        StoreVariableAsync(name, new Interpretation.Number(NumberType.UInt16, Conversion: Conversion.Create(scale, 0).Value, Display: NumberDisplay.Create(decimals, unit).Value), isObserved: true, address: address);

    /// <summary>Stores a coil in the only connection without typing it.</summary>
    public Task StoreCoilAsync(string name, int address) =>
        StoreVariableAsync(name, new Interpretation.State(), isObserved: true, address: address, area: ModbusArea.Coils);

    private async Task StoreVariableAsync(string name, Interpretation interpretation, bool isObserved, int? interval = null, int address = 1, ModbusArea area = ModbusArea.HoldingRegisters) =>
        Assert.IsType<SaveVariableOutcome.Saved>(await _services.GetRequiredService<SaveVariable>().ExecuteAsync(Stored[0].Id, Variable.Create(
            VariableId.New(),
            VariableName.Create(name).Value!,
            VariableDescription.Create("").Value!,
            area,
            ModbusAddress.Create(address, AddressBase.Zero).Value!,
            AddressBase.Zero,
            interpretation,
            interval is { } own ? ReadInterval.Create(own).Value : null,
            isObserved).Value!));

    /// <summary>Clicks an action of the list or, given a connection, of its menu, without waiting for its end.</summary>
    public void Pick(string action, string? connection = null)
    {
        if (connection is null)
        {
            Click(action);
        }
        else
        {
            PickItem(InRow<Avalonia.Controls.Button>(connection, "More"), action);
        }

        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Clicks an action in the menu of a variable, without waiting for its end.</summary>
    public void PickVariable(string action, string variable)
    {
        PickItem(InVariable<Avalonia.Controls.Button>(variable, "VariableActions"), action);
        Dispatcher.UIThread.RunJobs();
    }

    /// <param name="action">The name of the action or, when it is in a menu of the menu, both names with a slash between them.</param>
    private void PickItem(Avalonia.Controls.Button menu, string action)
    {
        var items = OpenMenu(menu);
        foreach (var name in action.Split('/'))
        {
            var item = items.Single(item => item.Name == name);

            // The pointer that just left another item may still close what this one opens, as it does for a very fast user.
            for (var tries = 0; tries == 0 || (item.ItemCount > 0 && !item.IsSubMenuOpen && tries < 5); tries++)
            {
                var popup = TopLevel.GetTopLevel(item)!;
                var center = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), popup)!.Value;
                popup.MouseDown(center, MouseButton.Left);
                popup.MouseUp(center, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
            }

            items = [.. item.Items.OfType<MenuItem>()];
        }
    }

    /// <summary>The actions in the menu of a connection that can be used now.</summary>
    public IReadOnlyList<string?> EnabledActions(string connection) => ActionsOf(InRow<Avalonia.Controls.Button>(connection, "More"));

    /// <summary>The actions in a menu that can be used now.</summary>
    public IReadOnlyList<string?> ActionsOf(Avalonia.Controls.Button menu)
    {
        IReadOnlyList<string?> names = [.. OpenMenu(menu).Where(item => item is { IsEffectivelyEnabled: true, IsVisible: true }).Select(item => item.Name)];
        menu.Flyout!.Hide();
        return names;
    }

    private List<MenuItem> OpenMenu(Avalonia.Controls.Button more)
    {
        Click(more);
        Dispatcher.UIThread.RunJobs();
        return [.. ((MenuFlyout)more.Flyout!).Items.OfType<MenuItem>()];
    }

    /// <summary>A control in the row of a connection, which the list scrolls to.</summary>
    public T InRow<T>(string connection, string control)
        where T : Control => InRow<T>(control, row => (row as ConnectionRow)?.Name == connection);

    /// <summary>A control in the row of a variable that is on screen.</summary>
    public T InVariable<T>(string variable, string control)
        where T : Control => InRow<T>(control, row => (row as VariableRow)?.Name == variable);

    /// <summary>A control in the row of a variable, without scrolling to it.</summary>
    public Control InVariableAsItIs(string variable, string control) =>
        Window.GetVisualDescendants().OfType<Control>().Single(shown => shown.Name == control && shown.IsEffectivelyVisible && (shown.DataContext as VariableRow)?.Name == variable);

    private T InRow<T>(string control, Func<object?, bool> isRow)
        where T : Control
    {
        Dispatcher.UIThread.RunJobs();
        var found = Window.GetVisualDescendants().OfType<T>().Single(shown => shown.Name == control && shown.IsEffectivelyVisible && isRow(shown.DataContext));
        found.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        return found;
    }

    public bool IsAsking => Window.GetVisualDescendants().OfType<QuestionDialog>().Any();

    /// <summary>The title and the text of the open question.</summary>
    public IReadOnlyList<string?> Question => [.. TextsIn("Question").Take(2)];

    /// <summary>Clicks an answer of the open question and waits for what follows it.</summary>
    public async Task AnswerAsync(string answer)
    {
        Click(answer);
        await SettleAsync();
        await (OpenConnection.BackCommand.ExecutionTask ?? Task.CompletedTask);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Clicks Test reading in the modal of a variable and waits for the result.</summary>
    public async Task TestVariableAsync()
    {
        Click("TestVariable");
        await (Variables.Editor!.TestCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not start a test."));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>The button Observe of each row of the reading, from top to bottom.</summary>
    public IReadOnlyList<Control> ObserveButtons => [.. Window.GetVisualDescendants().OfType<Avalonia.Controls.Button>()
        .Where(button => button.Name == "Observe" && button.IsEffectivelyVisible)
        .OrderBy(button => button.TranslatePoint(default, Window)!.Value.Y)];

    /// <summary>Whether the row of the reading, counted from 0, says that its address is observed.</summary>
    public bool IsRowObserved(int row)
    {
        Dispatcher.UIThread.RunJobs();
        return ((ReadRow)ObserveButtons[row].DataContext!).IsObserved && ObserveButtons[row].Classes.Contains("observed");
    }

    /// <summary>The variables that stand out from the others, from top to bottom.</summary>
    public IReadOnlyList<string?> Highlighted
    {
        get
        {
            Dispatcher.UIThread.RunJobs();
            return [.. Window.GetVisualDescendants().OfType<Border>()
                .Where(row => row.Name == "VariableRow" && row.IsEffectivelyVisible && row.Classes.Contains("highlighted"))
                .OrderBy(row => row.TranslatePoint(default, Window)!.Value.Y)
                .Select(row => (row.DataContext as VariableRow)?.Name)];
        }
    }

    /// <summary>Bit 0 of the first row of the reading.</summary>
    public Control LastBit => Window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Name == "Bit").Take(16).Last();

    /// <summary>Clicks Observe on a row of the reading, counted from 0.</summary>
    public void ClickObserve(int row)
    {
        Dispatcher.UIThread.RunJobs();
        Click(ObserveButtons[row]);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Clicks Reconnect and waits for the result.</summary>
    public async Task ReconnectAsync()
    {
        Pick("Reconnect");
        await (OpenConnection.ReconnectCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not start a connection."));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Waits until the observation makes the screen show something.</summary>
    public async Task UntilAsync(Func<bool> isShown)
    {
        // This may hear of a change before the screen does, and then no other signal comes: it looks again by itself, too.
        var started = Stopwatch.GetTimestamp();
        for (Dispatcher.UIThread.RunJobs(); !isShown(); Dispatcher.UIThread.RunJobs())
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(20), "The screen never showed it.");
            await _observed.WaitAsync(TimeSpan.FromMilliseconds(50), TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Waits until the row of a variable shows that value.</summary>
    public Task UntilValueAsync(string variable, string value) => UntilAsync(() => ValueOf(variable) == value);

    /// <summary>The value that the row of a variable shows, or null.</summary>
    public string? ValueOf(string variable) => TextOf(variable, "VariableValue");

    /// <summary>What the row of a variable says about its value, or null.</summary>
    public string? StateOf(string variable) => TextOf(variable, "VariableState");

    /// <summary>A text in the row of a variable, or null when it is not shown.</summary>
    public string? TextOf(string variable, string name)
    {
        Dispatcher.UIThread.RunJobs();
        var text = Window.GetVisualDescendants().OfType<TextBlock>().Single(shown => shown.Name == name && (shown.DataContext as VariableRow)?.Name == variable);
        return text.IsEffectivelyVisible ? text.Text : null;
    }

    public bool IsEditingVariable => Window.GetVisualDescendants().OfType<VariableEditor>().Any();

    /// <summary>Opens the modal of a new variable, and types its name and its address.</summary>
    public void OpenNewVariable(string name, string address)
    {
        Pick("NewVariable");
        Type("VariableEditName", name);
        Type("VariableEditAddress", address);
    }

    /// <summary>Stores a variable through the modal.</summary>
    public async Task CreateVariableAsync(string name, string address)
    {
        OpenNewVariable(name, address);
        await SaveVariableAsync();
    }

    /// <summary>Stores a variable on the list of variables, and returns to the screen that was open.</summary>
    public async Task StoreElsewhereAsync(string name, string address)
    {
        var wasReading = ShowsReadings;
        ShowVariables();
        await CreateVariableAsync(name, address);
        if (wasReading)
        {
            ShowReading();
        }
    }

    /// <summary>Name, description and address as the open modal of a variable shows them.</summary>
    public IReadOnlyList<string?> VariableForm => [.. new[] { "VariableEditName", "VariableEditDescription", "VariableEditAddress" }.Select(name => Find<TextBox>(name).Text)];

    /// <summary>Picks an interpretation by the name that the selector shows.</summary>
    public void ChooseInterpretation(string name)
    {
        Choose("VariableEditInterpretation", Interpretations.ToList().FindIndex(option => option.Name == name));
        Dispatcher.UIThread.RunJobs();
    }

    public string? InterpretationShown => (Find<ComboBox>("VariableEditInterpretation").SelectedItem as LocalizedOption)?.Name;

    private IEnumerable<LocalizedOption> Interpretations => Find<ComboBox>("VariableEditInterpretation").Items.Cast<LocalizedOption>();

    /// <summary>The orders that the open modal offers.</summary>
    public IReadOnlyList<OrderOption> Orders => [.. OrderTiles.Select(tile => (OrderOption)tile.DataContext!)];

    /// <summary>The order that the open modal marks.</summary>
    public string SelectedOrder => ((OrderOption)OrderTiles.Single(tile => tile.IsChecked == true).DataContext!).Name;

    public void ChooseOrder(string name)
    {
        Dispatcher.UIThread.RunJobs();
        Click(OrderTiles.Single(tile => ((OrderOption)tile.DataContext!).Name == name));
        Dispatcher.UIThread.RunJobs();
    }

    private IEnumerable<RadioButton> OrderTiles => Window.GetVisualDescendants().OfType<RadioButton>().Where(tile => tile.Name == "VariableEditOrder");

    /// <summary>Clicks the checkbox of a variable and waits until the choice is stored.</summary>
    public async Task ToggleObservedAsync(string variable)
    {
        Click(InVariable<CheckBox>(variable, "VariableObserved"));
        await SettleAsync();
    }

    /// <summary>Clicks Save in the modal of a variable and waits for what follows it.</summary>
    public async Task SaveVariableAsync()
    {
        var editor = Variables.Editor ?? throw new InvalidOperationException("The modal is not open.");
        Click("SaveVariable");
        await (editor.SaveCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not start a save."));
        Dispatcher.UIThread.RunJobs();
    }

    public bool ShowsAlerts => Window.GetVisualDescendants().OfType<AlertsView>().Any();

    public bool IsEditingAlert => Window.GetVisualDescendants().Any(control => control is AlertEditor or CommunicationEditor);

    /// <summary>What triggered, from top to bottom.</summary>
    public IReadOnlyList<string?> Events => TextsOf("EventName");

    /// <summary>Clicks an action in the menu of an alert, without waiting for its end.</summary>
    public void PickAlert(string action, string alert)
    {
        PickItem(AlertMenu(alert), action);
        Dispatcher.UIThread.RunJobs();
    }

    public Avalonia.Controls.Button AlertMenu(string alert) => InRow<Avalonia.Controls.Button>("AlertActions", row => (row as AlertRow)?.Name == alert);

    public Avalonia.Controls.Button CommunicationMenu => InRow<Avalonia.Controls.Button>("AlertActions", row => row is CommunicationRow);

    /// <summary>The texts with that name in the alerts that the user created, from top to bottom.</summary>
    public IReadOnlyList<string?> AlertTexts(string name) => ItemTexts<AlertRow>(name);

    /// <summary>The same in the communication alert.</summary>
    public IReadOnlyList<string?> CommunicationTexts(string name) => ItemTexts<CommunicationRow>(name);

    /// <summary>The states of the alerts that the user created, from top to bottom.</summary>
    public IReadOnlyList<string?> AlertStates => [.. All<Badge>("AlertState").Where(badge => badge.DataContext is AlertRow).Select(badge => badge.Text)];

    private IReadOnlyList<string?> ItemTexts<T>(string name) => [.. All<TextBlock>(name).Where(text => text.DataContext is T).Select(text => text.Text)];

    /// <summary>Clicks an action in the menu of the communication alert, without waiting for its end.</summary>
    public void PickCommunication(string action)
    {
        PickItem(CommunicationMenu, action);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Opens the modal of a new alert, types its name and chooses the first condition by the position of each option.</summary>
    public void OpenNewAlert(string name, int variable, int comparison = 0)
    {
        Pick("NewAlert");
        Type("AlertEditName", name);
        Choose("ConditionVariable", variable);
        Dispatcher.UIThread.RunJobs();
        Choose("ConditionComparison", comparison);
    }

    /// <summary>Stores that many alerts of any change of a variable without using the screen.</summary>
    public async Task StoreAlertsAsync(int count, VariableId variable)
    {
        foreach (var number in Enumerable.Range(1, count))
        {
            Assert.IsType<SaveAlertOutcome.Saved>(await _services.GetRequiredService<SaveAlert>().ExecuteAsync(
                Stored[0].Id,
                AlertRule.Create(AlertId.New(), AlertName.Create($"Alert {number}").Value!, Joining.All, [new(Joining.All, [new(variable, new Comparison.OfChange())])], AlertTiming.None, isEnabled: true).Value!,
                isNew: true));
        }
    }

    /// <summary>Clicks Save in the modal of an alert and waits for what follows it.</summary>
    public async Task SaveAlertAsync()
    {
        var editor = Alerts.Editor ?? throw new InvalidOperationException("The modal is not open.");
        Click("SaveAlert");
        await (editor.SaveCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not start a save."));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Waits until every write that the screen started is stored.</summary>
    public async Task SettleAsync()
    {
        await ViewModel.WhenIdleAsync();
        await Variables.WhenIdleAsync();
        await Alerts.WhenIdleAsync();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>The names on the list, from top to bottom.</summary>
    public IReadOnlyList<string?> Connections => TextsOf("RowName");

    public bool IsEditing => Window.GetVisualDescendants().OfType<ConnectionEditor>().Any();

    public ConnectionEditorViewModel Editor => ViewModel.Editor ?? throw new InvalidOperationException("The modal is not open.");

    /// <summary>Name, host, port, Unit ID and timeout as the open modal shows them.</summary>
    public IReadOnlyList<string?> Form => [.. new[] { "EditName", "Host", "Port", "Unit", "Timeout" }.Select(name => Find<TextBox>(name).Text)];

    /// <summary>What the modal shows about a stored connection. It opens the modal and leaves it.</summary>
    public IReadOnlyList<string?> FormOf(string name)
    {
        OpenEdit(name);
        var form = Form;
        Click("CancelEdit");
        Dispatcher.UIThread.RunJobs();
        Assert.False(IsEditing);
        return form;
    }

    public async Task TestAsync()
    {
        Click("Test");
        await (Editor.TestCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not start a test."));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Chooses an item of the tray by its position.</summary>
    public void PickInTray(int index)
    {
        var item = TrayItems[index];
        Assert.True(item.IsEnabled);
        item.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Exits from the tray, which a modal does not cover.</summary>
    public void Exit() => PickInTray(2);

    /// <summary>Waits for the end that <see cref="Exit"/> asked for.</summary>
    public Task UntilEndedAsync() => UntilAsync(() => HasEnded);

    /// <summary>Closes the window as the user does.</summary>
    public void CloseWindow()
    {
        Window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    public void Dispose()
    {
        if (!HasEnded)
        {
            _ = _services.GetRequiredService<ApplicationExit>().ExitAsync();
        }

        for (var limit = Stopwatch.StartNew(); !HasEnded && limit.Elapsed < TimeSpan.FromSeconds(10);)
        {
            // What a test typed and did not save is not worth a question.
            Questions.Current?.ReplyCommand.Execute(Answer.Confirm);
            Dispatcher.UIThread.RunJobs();
        }

        _presenter.Dispose();
        if (_ownServer)
        {
            Server.Dispose();
        }

        _services.Dispose();
        _ownFolder?.Dispose();
    }
}
