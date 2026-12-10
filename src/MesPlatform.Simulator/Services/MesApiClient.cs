using System.Net.Http.Json;
using System.Text.Json;
using MesPlatform.Simulator.Models;

namespace MesPlatform.Simulator.Services;

public sealed class MesApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;

    public MesApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<MachineInfo>> GetMachinesAsync(CancellationToken ct)
    {
        var result = await _httpClient.GetFromJsonAsync<List<MachineInfo>>(
            "api/simulator/machines",
            JsonOptions,
            ct);

        return result ?? [];
    }

    public async Task<List<SimulatorCommand>> GetCommandsAsync(CancellationToken ct)
    {
        var result = await _httpClient.GetFromJsonAsync<List<SimulatorCommand>>(
            "api/simulator/commands",
            JsonOptions,
            ct);

        return result ?? [];
    }

    public async Task SendTelemetryAsync(TelemetryPayload payload, CancellationToken ct)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "api/telemetry/ingest",
            payload,
            JsonOptions,
            ct);

        response.EnsureSuccessStatusCode();
    }
}
