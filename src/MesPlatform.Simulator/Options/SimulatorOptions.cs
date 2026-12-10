namespace MesPlatform.Simulator.Options;

public sealed class SimulatorOptions
{
    public const string SectionName = "Simulator";

    public string ApiBaseUrl { get; set; } = "http://localhost:5000";
    public string ApiKey { get; set; } = "MesSimulator_Dev_ApiKey_2026!";
    public int MinIntervalSeconds { get; set; } = 3;
    public int MaxIntervalSeconds { get; set; } = 5;
    public int CommandPollIntervalSeconds { get; set; } = 2;
    public double RandomFaultProbability { get; set; } = 0.015;
    public double RandomOverheatProbability { get; set; } = 0.015;
}
