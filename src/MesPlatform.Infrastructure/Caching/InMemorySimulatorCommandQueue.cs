using System.Collections.Concurrent;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Telemetry;

namespace MesPlatform.Infrastructure.Caching;

public class InMemorySimulatorCommandQueue : ISimulatorCommandQueue
{
    private readonly ConcurrentQueue<SimulatorCommandDto> _queue = new();

    public void Enqueue(SimulatorCommandDto command)
    {
        _queue.Enqueue(command);
    }

    public IReadOnlyList<SimulatorCommandDto> DequeueAll()
    {
        var commands = new List<SimulatorCommandDto>();
        while (_queue.TryDequeue(out var command))
        {
            commands.Add(command);
        }

        return commands;
    }

    public IReadOnlyList<SimulatorCommandDto> PeekAll()
    {
        return _queue.ToArray();
    }
}
