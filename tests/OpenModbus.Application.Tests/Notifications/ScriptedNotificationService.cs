using System.Threading.Channels;
using OpenModbus.Application.Notifications;

namespace OpenModbus.Application.Tests.Notifications;

/// <summary>A service that answers each notification when and how the test says.</summary>
internal sealed class ScriptedNotificationService : INotificationService
{
    private readonly Channel<Asked> _asked = Channel.CreateUnbounded<Asked>();

    public event EventHandler<Notification>? Clicked
    {
        add { }
        remove { }
    }

    /// <summary>Accepts everything at once.</summary>
    public bool Accepts { get; set; }

    public Task<NotificationFailure?> SendAsync(Notification notification, CancellationToken cancellationToken)
    {
        var asked = new Asked(notification, new(TaskCreationOptions.RunContinuationsAsynchronously));
        _asked.Writer.TryWrite(asked);
        return Accepts ? Task.FromResult<NotificationFailure?>(null) : asked.Answer.Task;
    }

    public async Task<Asked> NextAsync() => await _asked.Reader.ReadAsync(TestContext.Current.CancellationToken);

    public bool HasMore => _asked.Reader.TryPeek(out _);

    internal sealed record Asked(Notification Notification, TaskCompletionSource<NotificationFailure?> Answer);
}
