using MesPlatform.Application.DTOs.Telemetry;

namespace MesPlatform.Application.Common.Interfaces;

public interface ISimulatorCommandQueue
{
    void Enqueue(SimulatorCommandDto command);
    IReadOnlyList<SimulatorCommandDto> DequeueAll();
    IReadOnlyList<SimulatorCommandDto> PeekAll();
}
