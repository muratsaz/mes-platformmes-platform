using MesPlatform.Application.DTOs.Telemetry;

namespace MesPlatform.Application.Common.Interfaces;

public interface IMachineStateCache
{
    bool IsWarm { get; }
    void MarkWarm();
    void Set(MachineLiveStateDto state);
    MachineLiveStateDto? Get(int machineId);
    IReadOnlyList<MachineLiveStateDto> GetAll();
    void Remove(int machineId);
}
