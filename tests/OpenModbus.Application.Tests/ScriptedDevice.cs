using System.Threading.Channels;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Tests.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Application.Tests;

/// <summary>A device whose every answer is given by the test, one request after the other.</summary>
internal sealed class ScriptedDevice
{
    private readonly Channel<Request> _requests = Channel.CreateUnbounded<Request>();

    public ScriptedDevice(FakeConnector connector) => connector.Answer = range =>
    {
        var request = new Request(range);
        _requests.Writer.TryWrite(request);
        return request.Answered;
    };

    /// <summary>Whether the device received a request that the test did not take yet.</summary>
    public bool HasRequest => _requests.Reader.TryPeek(out _);

    public async Task<Request> NextAsync() => await _requests.Reader.ReadAsync(TestContext.Current.CancellationToken);

    /// <summary>Takes the next request and answers it.</summary>
    /// <returns>The address that was asked for.</returns>
    public async Task<int> AnswerAsync(params ushort[] values)
    {
        var request = await NextAsync();
        request.Reply(new ReadOutcome.Values(values));
        return request.Address;
    }

    internal sealed class Request(ReadRange range)
    {
        private readonly TaskCompletionSource<ReadOutcome> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Address => range.Start.Value;

        public ReadRange Range => range;

        public Task<ReadOutcome> Answered => _answer.Task;

        public void Reply(ReadOutcome outcome) => _answer.TrySetResult(outcome);
    }
}
