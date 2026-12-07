using System.Collections.Concurrent;
using ITManagement.Application.Common.Interfaces;
using ITManagement.Application.Contracts.Simulation;

namespace ITManagement.Infrastructure.Services;

/// <summary>
/// Singleton điều phối hàng đợi lệnh theo từng Agent và hoàn tất bất đồng bộ bằng <see cref="TaskCompletionSource{TResult}"/> trong bộ nhớ.
/// </summary>
public sealed class AgentOperationDispatcher : IAgentOperationDispatcher
{
    private readonly ConcurrentDictionary<Guid, ConcurrentQueue<AgentFileCommand>> _queues = new();
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<AgentFileResult>> _waiters = new();

    /// <inheritdoc />
    public void Enqueue(Guid agentId, AgentFileCommand command)
    {
        var queue = _queues.GetOrAdd(agentId, _ => new ConcurrentQueue<AgentFileCommand>());
        queue.Enqueue(command);
    }

    /// <inheritdoc />
    public AgentFileCommand? Dequeue(Guid agentId)
    {
        if (_queues.TryGetValue(agentId, out var queue) && queue.TryDequeue(out var command))
        {
            return command;
        }

        return null;
    }

    /// <inheritdoc />
    public void RegisterWaiting(Guid operationId, TaskCompletionSource<AgentFileResult> tcs) =>
        _waiters[operationId] = tcs;

    /// <inheritdoc />
    public bool TryComplete(Guid operationId, AgentFileResult result) =>
        _waiters.TryRemove(operationId, out var tcs) && tcs.TrySetResult(result);

    /// <inheritdoc />
    public void Cancel(Guid operationId)
    {
        if (_waiters.TryRemove(operationId, out var tcs))
        {
            tcs.TrySetCanceled();
        }
    }
}
