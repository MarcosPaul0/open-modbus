using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using OpenModbus.Application.Background;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure.Platform;

/// <summary>
/// A mutex tells who is the first, and the system frees it however the process ends. The others talk to the first
/// through a named pipe, which only this user can open and which is no network port.
/// </summary>
internal sealed class InstanceGuard(ConfigurationFolder folder, TimeProvider time) : IInstanceGuard, IDisposable
{
    private const byte Show = 1;
    private const byte Leave = 2;
    private const byte Done = 3;
    private const int AnyProcess = -1;

    // The first one may be between two callers, or ending, and then whoever calls must look at the mutex again.
    private const int ConnectMilliseconds = 250;
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _pause = TimeSpan.FromSeconds(1);

    // One for each configuration, which is what two processes must not use at the same time.
    private readonly string _name = $"openmodbus-{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(folder.Path))))[..16]}";
    private Mutex? _mutex;

    // The installer for Windows looks for this name, in packaging/windows/openmodbus.iss, and changes no file while it exists.
    private const string RunningName = "OpenModbusRunning";
    private Mutex? _running;

    // Without a folder of its own, the pipe would be in the temporary one, which may differ between two sessions of the user.
    internal string PipeName => OperatingSystem.IsWindows() ? _name : $"/tmp/{_name}";

    public bool TryTake()
    {
        try
        {
            _mutex ??= new Mutex(false, _name, new NamedWaitHandleOptions { CurrentUserOnly = true, CurrentSessionOnly = false });
            return Announce(_mutex.WaitOne(TimeSpan.Zero));
        }
        catch (AbandonedMutexException)
        {
            // The last one ended without freeing it, and now it belongs to this one.
            return Announce(true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            // Nobody knows whether there is another one, and two must never run.
            return false;
        }
    }

    public async Task ServeAsync(Func<Task> show, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await AnswerOneAsync(show, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                // Whoever called went away, said nothing or is another user. Without the pause, a pipe that
                // cannot be created would keep the processor busy.
                await Task.Delay(_pause, time, cancellationToken).ContinueWith(_ => { }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default).ConfigureAwait(false);
            }
        }
    }

    public async Task<bool> CallAsync(bool shows, CancellationToken cancellationToken)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(ConnectMilliseconds, cancellationToken).ConfigureAwait(false);
            if (OperatingSystem.IsWindows())
            {
                // Windows lets a window come to the front only when the process that the user started allows it.
                AllowSetForegroundWindow(AnyProcess);
            }

            await pipe.WriteAsync(new[] { shows ? Show : Leave }, cancellationToken).ConfigureAwait(false);
            var answer = new byte[1];
            return await pipe.ReadAsync(answer, cancellationToken).ConfigureAwait(false) == 1 && answer[0] == Done;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or TimeoutException or OperationCanceledException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        _mutex?.Dispose();
        _running?.Dispose();
    }

    private bool Announce(bool isFirst)
    {
        if (isFirst && OperatingSystem.IsWindows())
        {
            _running ??= new Mutex(false, RunningName);
        }

        return isFirst;
    }

    private async Task AnswerOneAsync(Func<Task> show, CancellationToken cancellationToken)
    {
        using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
        using var patience = new CancellationTokenSource(_patience, time);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, patience.Token);
        var asked = new byte[1];
        if (await pipe.ReadAsync(asked, limit.Token).ConfigureAwait(false) == 0)
        {
            return;
        }

        if (asked[0] == Show)
        {
            await show().WaitAsync(limit.Token).ConfigureAwait(false);
        }

        await pipe.WriteAsync(new[] { Done }, limit.Token).ConfigureAwait(false);
        await pipe.FlushAsync(limit.Token).ConfigureAwait(false);
        if (OperatingSystem.IsWindows())
        {
            // Closing it earlier would throw away what was not read yet.
            pipe.WaitForPipeDrain();
        }
    }

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);
}
