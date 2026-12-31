namespace OpenModbus.Application.Reading;

/// <summary>How long the last requests of the open connection took.</summary>
internal sealed class RequestTimes
{
    private const int Kept = 100;

    private readonly Queue<TimeSpan> _times = [];
    private TimeSpan _total;

    /// <summary>Null while no request was answered.</summary>
    public TimeSpan? Mean => _times.Count == 0 ? null : _total / _times.Count;

    public void Add(TimeSpan time)
    {
        _times.Enqueue(time);
        _total += time;
        if (_times.Count > Kept)
        {
            _total -= _times.Dequeue();
        }
    }

    public void Clear()
    {
        _times.Clear();
        _total = TimeSpan.Zero;
    }
}
