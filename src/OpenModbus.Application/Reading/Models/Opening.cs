namespace OpenModbus.Application.Reading;

/// <summary>One opening of the connection. The schedule of every variable counts from its start.</summary>
internal sealed class Opening(long start)
{
    public long Start => start;
}
