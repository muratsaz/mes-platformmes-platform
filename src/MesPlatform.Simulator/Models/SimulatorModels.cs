namespace MesPlatform.Simulator.Models;

public sealed record MachineInfo(
    int Id,
    string Code,
    string Name,
    string MachineType,
    decimal IdealCycleTimeSeconds,
    decimal MaxTemperatureThreshold,
    decimal MinSpeedThreshold,
    string Status);

public sealed record TelemetryPayload(
    int MachineId,
    string Status,
    decimal Speed,
    decimal Temperature,
    int GoodCountDelta,
    int ScrapCountDelta,
    DateTime TimestampUtc);

public sealed record SimulatorCommand(
    int MachineId,
    string MachineCode,
    string Scenario,
    int DurationSeconds,
    DateTime IssuedAtUtc);

public sealed class MachineSimulationState
{
    private const decimal AmbientTemperature = 35.0m;
    private const decimal IdleTemperature = 38.0m;

    private readonly object _sync = new();
    private double _pendingUnits;

    public MachineSimulationState(MachineInfo machineInfo)
    {
        MachineInfo = machineInfo;
        CurrentStatus = string.IsNullOrWhiteSpace(machineInfo.Status)
            ? "Running"
            : machineInfo.Status;

        if (string.Equals(CurrentStatus, "Running", StringComparison.OrdinalIgnoreCase))
        {
            CurrentTemperature = Math.Round(machineInfo.MaxTemperatureThreshold * 0.78m, 2);
            CurrentSpeed = Math.Round(machineInfo.MinSpeedThreshold * 1.18m, 2);
        }
        else
        {
            CurrentTemperature = AmbientTemperature;
            CurrentSpeed = 0m;

            if (string.Equals(CurrentStatus, "Down", StringComparison.OrdinalIgnoreCase))
            {
                ActiveScenario = "Fault";
                ScenarioExpiresAtUtc = DateTime.UtcNow.AddSeconds(60);
            }
        }
    }

    public MachineInfo MachineInfo { get; }

    public string CurrentStatus { get; private set; }
    public decimal CurrentTemperature { get; private set; }
    public decimal CurrentSpeed { get; private set; }
    public string? ActiveScenario { get; private set; }
    public DateTime? ScenarioExpiresAtUtc { get; private set; }

    public bool ApplyCommand(SimulatorCommand command, DateTime nowUtc)
    {
        lock (_sync)
        {
            if (string.Equals(command.Scenario, "Recover", StringComparison.OrdinalIgnoreCase))
            {
                ActiveScenario = null;
                ScenarioExpiresAtUtc = null;
                CurrentStatus = "Running";
                return true;
            }

            var normalizedScenario = command.Scenario.Trim().ToLowerInvariant() switch
            {
                "fault" => "Fault",
                "overheat" => "Overheat",
                "lowspeed" => "LowSpeed",
                _ => null
            };

            if (normalizedScenario is null)
            {
                return false;
            }

            ActiveScenario = normalizedScenario;
            var durationSeconds = Math.Max(1, command.DurationSeconds);
            ScenarioExpiresAtUtc = nowUtc.AddSeconds(durationSeconds);
            return true;
        }
    }

    public TelemetryPayload GenerateNextTelemetry(
        double elapsedSeconds,
        double randomFaultProbability,
        double randomOverheatProbability,
        DateTime nowUtc,
        out string? triggeredRandomScenario,
        out bool recoveredFromExpiredScenario)
    {
        lock (_sync)
        {
            triggeredRandomScenario = null;
            recoveredFromExpiredScenario = false;

            if (ActiveScenario is not null && ScenarioExpiresAtUtc.HasValue && nowUtc >= ScenarioExpiresAtUtc.Value)
            {
                ActiveScenario = null;
                ScenarioExpiresAtUtc = null;
                CurrentStatus = "Running";
                recoveredFromExpiredScenario = true;
            }

            if (ActiveScenario is null
                && string.Equals(CurrentStatus, "Running", StringComparison.OrdinalIgnoreCase))
            {
                var roll = Random.Shared.NextDouble();
                if (roll < randomFaultProbability)
                {
                    ActiveScenario = "Fault";
                    ScenarioExpiresAtUtc = nowUtc.AddSeconds(Random.Shared.Next(20, 41));
                    triggeredRandomScenario = ActiveScenario;
                }
                else if (roll < randomFaultProbability + randomOverheatProbability)
                {
                    ActiveScenario = "Overheat";
                    ScenarioExpiresAtUtc = nowUtc.AddSeconds(Random.Shared.Next(15, 31));
                    triggeredRandomScenario = ActiveScenario;
                }
            }

            int goodCount = 0;
            int scrapCount = 0;

            if (ActiveScenario is not null)
            {
                switch (ActiveScenario)
                {
                    case "Fault":
                        CurrentStatus = "Down";
                        CurrentSpeed = 0m;
                        CurrentTemperature = DriftToward(CurrentTemperature, AmbientTemperature, 0.25m);
                        break;

                    case "Overheat":
                        CurrentStatus = "Running";
                        CurrentTemperature = Math.Round(
                            MachineInfo.MaxTemperatureThreshold + NextDecimal(6.0, 18.0), 2);
                        CurrentSpeed = Math.Round(
                            MachineInfo.MinSpeedThreshold * NextDecimal(1.10, 1.30) * 0.85m, 2);
                        (goodCount, scrapCount) = ProduceUnits(elapsedSeconds, speedFactor: 0.85);
                        break;

                    case "LowSpeed":
                        CurrentStatus = "Running";
                        CurrentSpeed = Math.Round(
                            MachineInfo.MinSpeedThreshold * NextDecimal(0.55, 0.75), 2);
                        CurrentTemperature = Math.Round(
                            MachineInfo.MaxTemperatureThreshold * NextDecimal(0.72, 0.88), 2);
                        (goodCount, scrapCount) = ProduceUnits(elapsedSeconds, speedFactor: 0.65);
                        break;
                }
            }
            else if (string.Equals(CurrentStatus, "Maintenance", StringComparison.OrdinalIgnoreCase))
            {
                CurrentStatus = "Maintenance";
                CurrentSpeed = 0m;
                CurrentTemperature = DriftToward(CurrentTemperature, AmbientTemperature, 0.20m);
            }
            else if (string.Equals(CurrentStatus, "Idle", StringComparison.OrdinalIgnoreCase))
            {
                if (Random.Shared.NextDouble() < 0.12)
                {
                    CurrentStatus = "Running";
                    CurrentSpeed = Math.Round(
                        MachineInfo.MinSpeedThreshold * NextDecimal(1.10, 1.30), 2);
                    CurrentTemperature = Math.Round(
                        MachineInfo.MaxTemperatureThreshold * NextDecimal(0.72, 0.88), 2);
                    (goodCount, scrapCount) = ProduceUnits(elapsedSeconds, speedFactor: 1.0);
                }
                else
                {
                    CurrentStatus = "Idle";
                    CurrentSpeed = 0m;
                    CurrentTemperature = DriftToward(CurrentTemperature, IdleTemperature, 0.20m);
                }
            }
            else
            {
                CurrentStatus = "Running";
                CurrentSpeed = Math.Round(
                    MachineInfo.MinSpeedThreshold * NextDecimal(1.10, 1.30), 2);
                CurrentTemperature = Math.Round(
                    MachineInfo.MaxTemperatureThreshold * NextDecimal(0.72, 0.88), 2);
                (goodCount, scrapCount) = ProduceUnits(elapsedSeconds, speedFactor: 1.0);
            }

            return new TelemetryPayload(
                MachineInfo.Id,
                CurrentStatus,
                CurrentSpeed,
                CurrentTemperature,
                goodCount,
                scrapCount,
                nowUtc);
        }
    }

    private (int Good, int Scrap) ProduceUnits(double elapsedSeconds, double speedFactor)
    {
        if (MachineInfo.IdealCycleTimeSeconds <= 0 || elapsedSeconds <= 0)
        {
            return (0, 0);
        }

        var efficiency = 0.88 + (Random.Shared.NextDouble() * 0.12);
        var theoreticalUnits = elapsedSeconds / (double)MachineInfo.IdealCycleTimeSeconds;
        var producedFloat = (theoreticalUnits * efficiency * speedFactor) + _pendingUnits;

        var totalUnits = (int)Math.Floor(producedFloat);
        _pendingUnits = producedFloat - totalUnits;

        if (totalUnits <= 0)
        {
            return (0, 0);
        }

        var defectRate = 0.01 + (Random.Shared.NextDouble() * 0.02);
        int scrap = 0;
        for (var i = 0; i < totalUnits; i++)
        {
            if (Random.Shared.NextDouble() < defectRate)
            {
                scrap++;
            }
        }

        return (totalUnits - scrap, scrap);
    }

    private static decimal DriftToward(decimal current, decimal target, decimal factor)
    {
        var next = current + ((target - current) * factor);
        if (current > target && next < target)
        {
            next = target;
        }

        return Math.Round(next, 2);
    }

    private static decimal NextDecimal(double min, double max)
    {
        return (decimal)(min + (Random.Shared.NextDouble() * (max - min)));
    }
}
