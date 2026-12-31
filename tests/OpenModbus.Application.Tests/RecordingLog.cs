using System.Collections.Concurrent;
using OpenModbus.Application.Diagnostics;

namespace OpenModbus.Application.Tests;

/// <summary>Keeps the entries of the log in memory.</summary>
internal sealed class RecordingLog : IErrorLog
{
    private readonly ConcurrentQueue<LogEntry> _entries = new();

    public IReadOnlyList<LogEntry> Entries => [.. _entries];

    public string Folder => "";

    public event EventHandler? Written;

    public void Write(LogEntry entry)
    {
        _entries.Enqueue(entry);
        Written?.Invoke(this, EventArgs.Empty);
    }

    public bool CreateFolder() => true;
}
