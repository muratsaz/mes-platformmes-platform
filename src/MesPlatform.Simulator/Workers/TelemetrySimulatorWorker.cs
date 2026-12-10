using System.Collections.Concurrent;
using MesPlatform.Simulator.Models;
using MesPlatform.Simulator.Options;
using MesPlatform.Simulator.Services;
using Microsoft.Extensions.Options;

namespace MesPlatform.Simulator.Workers;

public sealed class TelemetrySimulatorWorker : BackgroundService
{
    private readonly MesApiClient _apiClient;
    private readonly SimulatorOptions _options;
    private readonly ILogger<TelemetrySimulatorWorker> _logger;
    private readonly ConcurrentDictionary<int, MachineSimulationState> _machineStates = new();

    public TelemetrySimulatorWorker(
        MesApiClient apiClient,
        IOptions<SimulatorOptions> options,
        ILogger<TelemetrySimulatorWorker> logger)
    {
        _apiClient = apiClient;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "MES IoT Telemetry Simulator starting. Target API: {ApiBaseUrl}",
            _options.ApiBaseUrl);

        var machines = await WaitForMachinesAsync(stoppingToken);
        if (machines.Count == 0 || stoppingToken.IsCancellationRequested)
        {
            _logger.LogWarning("Simulator stopping before machines could be loaded.");
            return;
        }

        foreach (var machine in machines)
        {
            _machineStates[machine.Id] = new MachineSimulationState(machine);
        }

        _logger.LogInformation(
            "Initialized simulation for {MachineCount} active machines: {MachineCodes}",
            _machineStates.Count,
            string.Join(", ", machines.Select(m => m.Code)));

        var tasks = new List<Task>(_machineStates.Count + 1)
        {
            PollCommandsLoopAsync(stoppingToken)
        };

        foreach (var state in _machineStates.Values)
        {
            tasks.Add(RunMachineLoopAsync(state, stoppingToken));
        }

        await Task.WhenAll(tasks);

        _logger.LogInformation("MES IoT Telemetry Simulator stopped.");
    }

    private async Task<List<MachineInfo>> WaitForMachinesAsync(CancellationToken stoppingToken)
    {
        var attempt = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            attempt++;
            try
            {
                var machines = await _apiClient.GetMachinesAsync(stoppingToken);
                if (machines.Count > 0)
                {
                    return machines;
                }

                _logger.LogWarning(
                    "Attempt {Attempt}: API returned 0 active machines. Retrying in 3s...",
                    attempt);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return [];
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Attempt {Attempt}: Failed to fetch machines from {ApiBaseUrl}. Retrying in 3s...",
                    attempt,
                    _options.ApiBaseUrl);
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return [];
            }
        }

        return [];
    }

    private async Task PollCommandsLoopAsync(CancellationToken stoppingToken)
    {
        var pollInterval = TimeSpan.FromSeconds(Math.Max(1, _options.CommandPollIntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var commands = await _apiClient.GetCommandsAsync(stoppingToken);
                var nowUtc = DateTime.UtcNow;

                foreach (var cmd in commands)
                {
                    if (!_machineStates.TryGetValue(cmd.MachineId, out var state))
                    {
                        _logger.LogWarning(
                            "Received command '{Scenario}' for unknown machine ID {MachineId} ({MachineCode}).",
                            cmd.Scenario,
                            cmd.MachineId,
                            cmd.MachineCode);
                        continue;
                    }

                    if (state.ApplyCommand(cmd, nowUtc))
                    {
                        _logger.LogInformation(
                            "Applied simulator command '{Scenario}' to machine {MachineCode} (ID: {MachineId}) for {DurationSeconds}s.",
                            cmd.Scenario,
                            state.MachineInfo.Code,
                            cmd.MachineId,
                            cmd.DurationSeconds);
                    }
                    else
                    {
                        _logger.LogWarning(
                            "Ignored unsupported simulator scenario '{Scenario}' for machine {MachineCode} (ID: {MachineId}).",
                            cmd.Scenario,
                            state.MachineInfo.Code,
                            cmd.MachineId);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Transient error while polling simulator commands.");
            }

            try
            {
                await Task.Delay(pollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task RunMachineLoopAsync(MachineSimulationState state, CancellationToken stoppingToken)
    {
        var minSeconds = Math.Max(1, _options.MinIntervalSeconds);
        var maxSeconds = Math.Max(minSeconds, _options.MaxIntervalSeconds);

        try
        {
            var initialJitterMs = Random.Shared.Next(500, 2001);
            await Task.Delay(initialJitterMs, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var intervalSeconds = minSeconds + (Random.Shared.NextDouble() * (maxSeconds - minSeconds));

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(intervalSeconds), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            var payload = state.GenerateNextTelemetry(
                intervalSeconds,
                _options.RandomFaultProbability,
                _options.RandomOverheatProbability,
                DateTime.UtcNow,
                out var triggeredRandomScenario,
                out var recoveredFromExpiredScenario);

            if (recoveredFromExpiredScenario)
            {
                _logger.LogInformation(
                    "Machine {MachineCode} (ID: {MachineId}) scenario expired and recovered to Running.",
                    state.MachineInfo.Code,
                    state.MachineInfo.Id);
            }

            if (triggeredRandomScenario is not null)
            {
                _logger.LogWarning(
                    "Machine {MachineCode} (ID: {MachineId}) entered random '{Scenario}' anomaly.",
                    state.MachineInfo.Code,
                    state.MachineInfo.Id,
                    triggeredRandomScenario);
            }

            try
            {
                await _apiClient.SendTelemetryAsync(payload, stoppingToken);

                _logger.LogDebug(
                    "Sent telemetry for {MachineCode}: Status={Status}, Speed={Speed}, Temp={Temperature}°C, Good={Good}, Scrap={Scrap}",
                    state.MachineInfo.Code,
                    payload.Status,
                    payload.Speed,
                    payload.Temperature,
                    payload.GoodCountDelta,
                    payload.ScrapCountDelta);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to send telemetry for machine {MachineCode} (ID: {MachineId}). Will retry next cycle.",
                    state.MachineInfo.Code,
                    state.MachineInfo.Id);
            }
        }
    }
}
