using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MesPlatform.Application.DTOs.Machines;
using MesPlatform.Application.DTOs.WorkOrders;
using MesPlatform.Domain.Enums;
using MesPlatform.IntegrationTests.Infrastructure;

namespace MesPlatform.IntegrationTests;

public sealed class WorkOrderConcurrencyIntegrationTests : IClassFixture<MesWebApplicationFactory>
{
    private readonly MesWebApplicationFactory _factory;

    public WorkOrderConcurrencyIntegrationTests(MesWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task StartingSecondInProgressWorkOrderOnSameMachine_ShouldBeRejectedWithProblemDetails()
    {
        using var adminClient = await _factory.CreateAdminClientAsync();

        // 1. Find DOK-01 (already has an InProgress work order seeded)
        var machines = await adminClient.GetFromJsonAsync<List<MachineDto>>(
            "/api/machines",
            IntegrationTestHelpers.JsonOptions);
        machines.Should().NotBeNull();
        var dok01 = machines!.Single(m => m.Code == "DOK-01");
        dok01.ActiveWorkOrderSummary.Should().NotBeNull();

        // 2. Create a new Planned work order on DOK-01 -> 201 Created
        var createRequest = new CreateWorkOrderRequest(
            OrderNumber: "WO-2026-CONCURRENCY-01",
            MachineId: dok01.Id,
            ShiftId: null,
            ProductCode: "KMS-999-TST",
            ProductName: "Test Dokuma Kumaş",
            TargetQuantity: 1000,
            PlannedStartUtc: DateTime.UtcNow.AddHours(1),
            PlannedEndUtc: DateTime.UtcNow.AddHours(5));

        var createResponse = await adminClient.PostAsJsonAsync(
            "/api/work-orders",
            createRequest,
            IntegrationTestHelpers.JsonOptions);

        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdOrder = await createResponse.Content.ReadFromJsonAsync<WorkOrderDto>(
            IntegrationTestHelpers.JsonOptions);
        createdOrder.Should().NotBeNull();
        createdOrder!.Status.Should().Be(WorkOrderStatus.Planned);

        // 3. Attempt to transition second work order to InProgress -> 422 or 409 + application/problem+json
        var transitionResponse = await adminClient.PatchAsJsonAsync(
            $"/api/work-orders/{createdOrder.Id}/status",
            new UpdateWorkOrderStatusRequest(WorkOrderStatus.InProgress),
            IntegrationTestHelpers.JsonOptions);

        transitionResponse.StatusCode.Should().BeOneOf(
            HttpStatusCode.UnprocessableEntity,
            HttpStatusCode.Conflict);
        transitionResponse.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }
}
