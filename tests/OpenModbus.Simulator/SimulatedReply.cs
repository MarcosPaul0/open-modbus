namespace OpenModbus.Simulator;

/// <summary>What the simulator does with a request.</summary>
public abstract record SimulatedReply
{
    private SimulatedReply()
    {
    }

    /// <summary>Answers from <see cref="SimulatedMemory"/>.</summary>
    public sealed record Normal : SimulatedReply;

    public sealed record DeviceException(byte Code) : SimulatedReply;

    /// <summary>Closes the connection instead of answering.</summary>
    public sealed record Close : SimulatedReply;

    /// <summary>Answers with these bytes after the header: function code and data.</summary>
    public sealed record Raw(params byte[] Answer) : SimulatedReply;
}
