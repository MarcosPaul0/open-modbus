using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Composition;
using OpenModbus.Desktop.Screens.Connections;
using OpenModbus.Desktop.Shell;
using OpenModbus.Domain.Variables;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>The real window over the real services and a simulated server, used through the mouse and the keyboard.</summary>
internal sealed class ScreenRun : IDisposable
{
    private readonly ServiceProvider _services;

    /// <param name="systemLanguage">The language of the operating system. Tests must not depend on the real one.</param>
    public ScreenRun(string systemLanguage = "en-US")
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(systemLanguage);
        _services = CompositionRoot.Build(CompositionRoot.CreateServices().AddSingleton<TimeProvider>(Time));
        Window = new MainWindow { DataContext = _services.GetRequiredService<MainWindowViewModel>() };
        Window.Show();
    }

    /// <summary>Stands still until a test advances it, so that a slow machine never causes a timeout.</summary>
    public FakeTimeProvider Time { get; } = new();

    public SimulatedServer Server { get; } = SimulatedServer.Start();

    public MainWindow Window { get; }

    public ConnectionsViewModel ViewModel => _services.GetRequiredService<ConnectionsViewModel>();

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

    public async Task ReadAsync()
    {
        Click("Read");
        await (ViewModel.ReadCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not start a read."));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Clicks a button whose request stays unanswered until the timeout.</summary>
    public async Task ClickAndTimeOutAsync(string button, int milliseconds)
    {
        Click(button);
        await Server.WaitForRequestsAsync(1, TestContext.Current.CancellationToken);
        Time.Advance(TimeSpan.FromMilliseconds(milliseconds));
        await (button == "Test" ? ViewModel.TestCommand : ViewModel.ReadCommand).ExecutionTask!;
        Dispatcher.UIThread.RunJobs();
    }

    public async Task TestAsync()
    {
        Click("Test");
        await (ViewModel.TestCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not start a test."));
        Dispatcher.UIThread.RunJobs();
    }

    public void Dispose()
    {
        Window.Close();
        Server.Dispose();
        _services.Dispose();
    }
}
