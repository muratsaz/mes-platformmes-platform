using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MesPlatform.Application.DTOs.Alerts;
using MesPlatform.Application.DTOs.Dashboard;
using MesPlatform.Application.DTOs.Downtimes;
using MesPlatform.Application.DTOs.Machines;
using MesPlatform.Application.DTOs.Telemetry;
using MesPlatform.Domain.Enums;
using MesPlatform.IntegrationTests.Infrastructure;

namespace MesPlatform.IntegrationTests;

public sealed class TelemetryToReportsFlowIntegrationTests : IClassFixture<MesWebApplicationFactory>
{
    private readonly MesWebApplicationFactory _factory;

    public TelemetryToReportsFlowIntegrationTests(MesWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task IngestingCriticalFaultTelemetry_ShouldOpenDowntime_CreateAlerts_UpdateDashboard_AndExportCsv()
    {
        using var adminClient = await _factory.CreateAdminClientAsync();

        // 1. Find DOK-01 (Running, MaxTemperatureThreshold == 75)
        var machines = await adminClient.GetFromJsonAsync<List<MachineDto>>(
            "/api/machines",
            IntegrationTestHelpers.JsonOptions);
        machines.Should().NotBeNull();

        var dok01 = machines!.Single(m => m.Code == "DOK-01");
        dok01.Status.Should().Be(MachineStatus.Running);
        dok01.MaxTemperatureThreshold.Should().Be(75.00m);

        // 2. Ingest critical fault telemetry using Simulator API Key
        using var simulatorClient = _factory.CreateClient();
        simulatorClient.DefaultRequestHeaders.Add("X-Simulator-ApiKey", MesWebApplicationFactory.TestSimulatorApiKey);

        var ingestRequest = new TelemetryIngestRequest(
            MachineId: dok01.Id,
            Status: MachineStatus.Down,
            Speed: 0m,
            Temperature: 92.5m,
            GoodCountDelta: 0,
            ScrapCountDelta: 0);

        var ingestResponse = await simulatorClient.PostAsJsonAsync(
            "/api/telemetry/ingest",
            ingestRequest,
            IntegrationTestHelpers.JsonOptions);

        // 3. Verify 200 OK
        ingestResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Verify open DowntimeEvent created for DOK-01
        var downtimesResponse = await adminClient.GetAsync($"/api/downtimes?machineId={dok01.Id}&onlyOpen=true");
        downtimesResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var openDowntimes = await downtimesResponse.Content.ReadFromJsonAsync<List<DowntimeEventDto>>(
            IntegrationTestHelpers.JsonOptions);
        openDowntimes.Should().NotBeNull();
        openDowntimes!.Should().ContainSingle(d => d.MachineId == dok01.Id && d.IsOpen);

        // 5. Verify Active Alerts contain both HighTemperature (Critical) and MachineFault (Critical)
        var alertsResponse = await adminClient.GetAsync($"/api/alerts?machineId={dok01.Id}&status=Active");
        alertsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var activeAlerts = await alertsResponse.Content.ReadFromJsonAsync<List<AlertDto>>(
            IntegrationTestHelpers.JsonOptions);
        activeAlerts.Should().NotBeNull();
        activeAlerts!.Should().Contain(a =>
            a.AlertType == AlertType.HighTemperature && a.Severity == AlertSeverity.Critical);
        activeAlerts.Should().Contain(a =>
            a.AlertType == AlertType.MachineFault && a.Severity == AlertSeverity.Critical);

        // 6. Verify Dashboard Summary
        var summaryResponse = await adminClient.GetAsync("/api/dashboard/summary");
        summaryResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var summary = await summaryResponse.Content.ReadFromJsonAsync<DashboardSummaryDto>(
            IntegrationTestHelpers.JsonOptions);
        summary.Should().NotBeNull();
        summary!.ActiveAlertsCount.Should().BeGreaterThan(0);
        summary.OpenDowntimesCount.Should().BeGreaterThan(0);
        summary.MachineCounts.Should().NotBeNull();
        summary.MachineCounts.Total.Should().Be(8);
        summary.MachineCounts.Down.Should().BeGreaterThanOrEqualTo(2);

        // 7. Verify CSV OEE Export
        var exportResponse = await adminClient.GetAsync("/api/reports/oee/export?format=csv");
        exportResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        exportResponse.Content.Headers.ContentType?.MediaType.Should().Be("text/csv");

        var csvBody = await exportResponse.Content.ReadAsStringAsync();
        csvBody.Should().Contain("MachineCode");
        csvBody.Should().Contain("DOK-01");
    }
}
