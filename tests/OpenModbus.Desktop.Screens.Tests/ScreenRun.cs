using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Composition;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Screens.Connections;
using OpenModbus.Desktop.Screens.Reading;
using OpenModbus.Desktop.Shell;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>The real window over the real services and a simulated server, used through the mouse and the keyboard.</summary>
internal sealed class ScreenRun : IDisposable
{
    private readonly ServiceProvider _services;
    private readonly TemporaryFolder? _ownFolder;

    /// <param name="systemLanguage">The language of the operating system. Tests must not depend on the real one.</param>
    /// <param name="folder">The configuration to open. Without one, the application opens for the first time.</param>
    public ScreenRun(string systemLanguage = "en-US", TemporaryFolder? folder = null)
    {
        _ownFolder = folder is null ? new() : null;
        Folder = folder ?? _ownFolder!;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(systemLanguage);
        var services = CompositionRoot.CreateServices(Folder.Path).AddSingleton<TimeProvider>(Time).AddSingleton<IFilePicker>(Files);
        var connector = services.Single(service => service.ServiceType == typeof(IModbusConnector)).ImplementationType!;
        services.AddSingleton(provider => new HeldConnector((IModbusConnector)ActivatorUtilities.CreateInstance(provider, connector)));
        services.AddSingleton<IModbusConnector>(provider => provider.GetRequiredService<HeldConnector>());
        _services = CompositionRoot.Build(services);
        _services.GetRequiredService<Workspace>().LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        Window = new MainWindow { DataContext = _services.GetRequiredService<MainWindowViewModel>() };
        Window.Show();
    }

    public TemporaryFolder Folder { get; }

    public HeldConnector Connector => _services.GetRequiredService<HeldConnector>();

    public FakeFilePicker Files { get; } = new();

    /// <summary>Stands still until a test advances it, so that a slow machine never causes a timeout.</summary>
    public FakeTimeProvider Time { get; } = new();

    public SimulatedServer Server { get; } = SimulatedServer.Start();

    public MainWindow Window { get; }

    public ConnectionsViewModel ViewModel => _services.GetRequiredService<ConnectionsViewModel>();

    public ReadingViewModel Reading => _services.GetRequiredService<ReadingViewModel>();

    public Questions Questions => _services.GetRequiredService<Questions>();

    public IReadOnlyList<ReadRow> Rows => [.. Find<ListBox>("Rows").Items.Cast<ReadRow>()];

    public T Find<T>(string name)
        where T : Control => Window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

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

    public void Type(string field, string text)
    {
        var box = Find<TextBox>(field);
        box.Focus();
        box.SelectAll();
        Window.KeyPressQwerty(PhysicalKey.Backspace, RawInputModifiers.None);
        Window.KeyTextInput(text);
    }

    public void Click(string name)
    {
        Dispatcher.UIThread.RunJobs();
        var control = Find<Control>(name);
        var center = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), Window)!.Value;
        Window.MouseDown(center, MouseButton.Left);
        Window.MouseUp(center, MouseButton.Left);
    }

    /// <summary>Picks an item of a selector by its position, with the arrow keys.</summary>
    public void Choose(string selector, int index)
    {
        var box = Find<ComboBox>(selector);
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

    /// <summary>Stores a connection to the simulated server and opens it, which shows the screen of the readings.</summary>
    public async Task ConnectAsync(string unit = "1", string timeout = "1000", string name = "Boiler")
    {
        Describe(name);
        Type("Unit", unit);
        Type("Timeout", timeout);
        await SaveAsync();
        await ConnectStoredAsync();
    }

    /// <summary>Clicks the button that connects and waits for the result.</summary>
    public async Task ConnectStoredAsync()
    {
        Click("Connect");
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
    public bool ShowsReadings => Window.GetVisualDescendants().OfType<ReadingView>().Any();

    public async Task ReadAsync()
    {
        Click("Read");
        await (Reading.ReadCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not start a read."));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Clicks a button whose request stays unanswered until the timeout.</summary>
    public async Task ClickAndTimeOutAsync(string button, int milliseconds)
    {
        Click(button);
        await Server.WaitForRequestsAsync(1, TestContext.Current.CancellationToken);
        Time.Advance(TimeSpan.FromMilliseconds(milliseconds));
        await (button == "Test" ? ViewModel.TestCommand : Reading.ReadCommand).ExecutionTask!;
        Dispatcher.UIThread.RunJobs();
    }

    public async Task SaveAsync()
    {
        Click("Save");
        await (ViewModel.Profiles.SaveCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not start a save."));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Fills the form of a profile that points to the simulated server.</summary>
    public void Describe(string name)
    {
        PointToServer();
        Type("ProfileName", name);
    }

    /// <summary>Saves one profile per name, each with its own Unit ID counted from 1, and leaves the last one selected.</summary>
    public async Task CreateProfilesAsync(params string[] names)
    {
        foreach (var (index, name) in names.Index())
        {
            Click("NewProfile");
            Describe(name);
            Type("Unit", $"{index + 1}");
            await SaveAsync();
        }
    }

    /// <summary>Stores profiles without typing them, for the tests that need many.</summary>
    public async Task StoreAsync(IEnumerable<string> names)
    {
        var workspace = _services.GetRequiredService<Workspace>();
        var settings = new TcpSettings(new(ServerHost.Create("plc.local").Value!, TcpPort.Create(502).Value!), UnitId.Create(1).Value!, ResponseTimeout.Create(1000).Value!);
        foreach (var name in names)
        {
            await workspace.SaveAsync(null, ProfileName.Create(name).Value!, settings);
        }

        Click("NewProfile");
    }

    /// <summary>Opens the menu of the profiles and clicks an action, without waiting for its end.</summary>
    public void Pick(string action)
    {
        var item = OpenMenu().Single(item => item.Name == action);
        var popup = TopLevel.GetTopLevel(item)!;
        var center = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), popup)!.Value;
        popup.MouseDown(center, MouseButton.Left);
        popup.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>The actions of the menu that can be used now.</summary>
    public IReadOnlyList<string?> EnabledActions()
    {
        IReadOnlyList<string?> names = [.. OpenMenu().Where(item => item.IsEffectivelyEnabled).Select(item => item.Name)];
        Find<Avalonia.Controls.Button>("More").Flyout!.Hide();
        return names;
    }

    private List<MenuItem> OpenMenu()
    {
        Click("More");
        Dispatcher.UIThread.RunJobs();
        return [.. ((MenuFlyout)Find<Avalonia.Controls.Button>("More").Flyout!).Items.OfType<MenuItem>()];
    }

    public bool IsAsking => TextsOf("PART_Title").Count > 0;

    /// <summary>Clicks an answer of the open question and waits for what follows it.</summary>
    public async Task AnswerAsync(string answer)
    {
        Click(answer);
        await ViewModel.Profiles.WhenIdleAsync();
        await (Reading.BackCommand.ExecutionTask ?? Task.CompletedTask);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Waits until every write that the screen started is stored.</summary>
    public Task WritesAsync() => ViewModel.Profiles.WhenIdleAsync();

    public void ChooseProfile(string name) => Choose("Profile", Profiles.ToList().IndexOf(name));

    public IReadOnlyList<string?> Form => [.. new[] { "ProfileName", "Host", "Port", "Unit", "Timeout" }.Select(name => Find<TextBox>(name).Text)];

    public string? SelectedProfile => (Find<ComboBox>("Profile").SelectedItem as ConnectionProfile)?.Name.Value;

    public IReadOnlyList<string> Profiles => [.. Find<ComboBox>("Profile").Items.Cast<ConnectionProfile>().Select(profile => profile.Name.Value)];

    public async Task TestAsync()
    {
        Click("Test");
        await (ViewModel.TestCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not start a test."));
        Dispatcher.UIThread.RunJobs();
    }

    public void Dispose()
    {
        Questions.Current?.ReplyCommand.Execute(Answer.Cancel);
        Window.Close();
        for (var limit = Stopwatch.StartNew(); Window.IsVisible && limit.Elapsed < TimeSpan.FromSeconds(10);)
        {
            // What a test typed and did not save is not worth a question.
            Questions.Current?.ReplyCommand.Execute(Answer.Discard);
            Dispatcher.UIThread.RunJobs();
        }

        Server.Dispose();
        _services.Dispose();
        _ownFolder?.Dispose();
    }
}
