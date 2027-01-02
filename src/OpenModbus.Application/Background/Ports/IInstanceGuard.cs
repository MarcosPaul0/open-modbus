namespace OpenModbus.Application.Background;

/// <summary>Keeps the application running only once for each user.</summary>
public interface IInstanceGuard
{
    /// <summary>Takes the place of the running application. It belongs to the calling thread, which must live as long as the process.</summary>
    /// <returns>False while another process has it.</returns>
    bool TryTake();

    /// <summary>Answers the ones that started after this one, until it is cancelled. It never fails.</summary>
    /// <param name="show">Shows the window. It may be called from any thread.</param>
    Task ServeAsync(Func<Task> show, CancellationToken cancellationToken);

    /// <summary>Tells the running application that this one started. It never fails.</summary>
    /// <param name="shows">Whether its window must come to the front.</param>
    /// <returns>Whether it answered.</returns>
    Task<bool> CallAsync(bool shows, CancellationToken cancellationToken);
}
