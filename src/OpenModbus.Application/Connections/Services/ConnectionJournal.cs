using OpenModbus.Application.Diagnostics;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Connections;

/// <summary>
/// Turns what happens to a connection into entries of the log, without repeating a reason. It has no lock
/// of its own: <see cref="Reconnector"/> uses every member under its lock.
/// </summary>
internal sealed class ConnectionJournal(ConnectionProfile connection)
{
    private readonly List<LogEntry> _entries = [];
    private ConnectionStatus _status = new ConnectionStatus.Connected();
    private ConnectionFailure? _reason;

    private ProfileName Name => connection.Name;

    private TcpEndpoint Server => connection.Settings.Endpoint;

    // An attempt that waits for its time was not made yet.
    private int AttemptsMade => _status switch
    {
        ConnectionStatus.Reconnecting { SecondsLeft: null } running => running.Attempt,
        ConnectionStatus.Reconnecting waiting => waiting.Attempt - 1,
        ConnectionStatus.Disconnected ended => ended.Attempts,
        _ => 0,
    };

    public void Follow(ConnectionStatus status)
    {
        switch (status)
        {
            case ConnectionStatus.Connected when _status is not ConnectionStatus.Connected:
                _entries.Add(new LogEntry.Reopened(Name, Server, AttemptsMade));
                break;
            case ConnectionStatus.Reconnecting(var cause, var failure, _, _):
                if (_status is ConnectionStatus.Connected)
                {
                    _reason = null;
                    _entries.Add(new LogEntry.Dropped(Name, Server, cause));
                }

                TellFailure(failure);
                break;
            case ConnectionStatus.Disconnected(_, var failure, var attempts):
                TellFailure(failure);
                _entries.Add(new LogEntry.AttemptsEnded(Name, Server, attempts, IsByUser: false));
                break;
        }

        _status = status;
    }

    /// <summary>The user left the connection.</summary>
    public void Leave()
    {
        if (_status is ConnectionStatus.Reconnecting)
        {
            _entries.Add(new LogEntry.AttemptsEnded(Name, Server, AttemptsMade, IsByUser: true));
        }
    }

    /// <summary>Gives what was not written yet, once.</summary>
    public IReadOnlyList<LogEntry> Take()
    {
        LogEntry[] entries = [.. _entries];
        _entries.Clear();
        return entries;
    }

    private void TellFailure(ConnectionFailure? failure)
    {
        if (failure is { } reason && reason != _reason)
        {
            _reason = reason;
            _entries.Add(new LogEntry.AttemptFailed(Name, Server, reason));
        }
    }
}
