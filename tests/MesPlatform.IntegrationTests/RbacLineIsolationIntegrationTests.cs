using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MesPlatform.Application.DTOs.Machines;
using MesPlatform.Domain.Enums;
using MesPlatform.IntegrationTests.Infrastructure;

namespace MesPlatform.IntegrationTests;

public sealed class RbacLineIsolationIntegrationTests : IClassFixture<MesWebApplicationFactory>
{
    private readonly MesWebApplicationFactory _factory;

    public RbacLineIsolationIntegrationTests(MesWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Operator_ShouldOnlySeeAssignedLineMachines_AndReceive403ForOtherLineEndpoints()
    {
        using var adminClient = await _factory.CreateAdminClientAsync();
        using var operatorClient = await _factory.CreateOperatorClientAsync();

        // 1. Operator GET /api/machines -> only LINE-DOK-A machines (DOK-01, DOK-02, DOK-03)
        var operatorMachinesResponse = await operatorClient.GetAsync("/api/machines");
        operatorMachinesResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var operatorMachines = await operatorMachinesResponse.Content.ReadFromJsonAsync<List<MachineDto>>(
            IntegrationTestHelpers.JsonOptions);
        operatorMachines.Should().NotBeNull();
        var operatorCodes = operatorMachines!.Select(m => m.Code).ToList();
        operatorCodes.Should().BeEquivalentTo(["DOK-01", "DOK-02", "DOK-03"]);
        operatorCodes.Should().NotContain(["IPL-01", "IPL-02", "EKS-01", "EKS-02", "KES-01"]);

        // 2. Find a machine from another line (EKS-01) via admin client
        var allMachines = await adminClient.GetFromJsonAsync<List<MachineDto>>(
            "/api/machines",
            IntegrationTestHelpers.JsonOptions);
        allMachines.Should().NotBeNull();
        var otherLineMachine = allMachines!.Single(m => m.Code == "EKS-01");

        // 3. Operator accessing other line machine endpoints -> 403 Forbidden
        var getMachineResponse = await operatorClient.GetAsync($"/api/machines/{otherLineMachine.Id}");
        getMachineResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var getOeeResponse = await operatorClient.GetAsync($"/api/oee/machine/{otherLineMachine.Id}");
        getOeeResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var getTelemetryResponse = await operatorClient.GetAsync($"/api/telemetry/machines/{otherLineMachine.Id}");
        getTelemetryResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var patchStatusResponse = await operatorClient.PatchAsJsonAsync(
            $"/api/machines/{otherLineMachine.Id}/status",
            new UpdateMachineStatusRequest(MachineStatus.Idle),
            IntegrationTestHelpers.JsonOptions);
        patchStatusResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
