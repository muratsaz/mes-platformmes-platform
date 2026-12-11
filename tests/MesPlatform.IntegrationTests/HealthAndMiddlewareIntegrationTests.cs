using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using MesPlatform.Application.DTOs.Auth;
using MesPlatform.Application.DTOs.Telemetry;
using MesPlatform.Domain.Enums;
using MesPlatform.IntegrationTests.Infrastructure;

namespace MesPlatform.IntegrationTests;

public sealed class HealthAndMiddlewareIntegrationTests : IClassFixture<MesWebApplicationFactory>
{
    private readonly MesWebApplicationFactory _factory;

    public HealthAndMiddlewareIntegrationTests(MesWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task HealthEndpoint_ShouldReturn200Ok_AndGenerateCorrelationIdHeader()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.TryGetValues("X-Correlation-Id", out var values).Should().BeTrue();
        values.Should().ContainSingle().Which.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task HealthEndpoint_ShouldEchoCustomCorrelationIdHeader()
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("X-Correlation-Id", "my-custom-trace-123");

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.TryGetValues("X-Correlation-Id", out var values).Should().BeTrue();
        values.Should().ContainSingle().Which.Should().Be("my-custom-trace-123");
    }

    [Fact]
    public async Task TelemetryIngest_WithMissingOrInvalidApiKey_ShouldReturn401ProblemDetailsWithCorrelationId()
    {
        using var client = _factory.CreateClient();
        var payload = new TelemetryIngestRequest(
            MachineId: 1,
            Status: MachineStatus.Running,
            Speed: 450m,
            Temperature: 60m,
            GoodCountDelta: 10,
            ScrapCountDelta: 0);

        // Missing API key
        var missingKeyResponse = await client.PostAsJsonAsync(
            "/api/telemetry/ingest",
            payload,
            IntegrationTestHelpers.JsonOptions);

        missingKeyResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        missingKeyResponse.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        var missingBody = await missingKeyResponse.Content.ReadAsStringAsync();
        using (var doc = JsonDocument.Parse(missingBody))
        {
            doc.RootElement.TryGetProperty("correlationId", out var correlationIdProp).Should().BeTrue();
            correlationIdProp.GetString().Should().NotBeNullOrWhiteSpace();
        }

        // Invalid API key
        using var invalidKeyRequest = new HttpRequestMessage(HttpMethod.Post, "/api/telemetry/ingest")
        {
            Content = JsonContent.Create(payload, options: IntegrationTestHelpers.JsonOptions)
        };
        invalidKeyRequest.Headers.Add("X-Simulator-ApiKey", "WrongKey_Invalid!");

        var invalidKeyResponse = await client.SendAsync(invalidKeyRequest);
        invalidKeyResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        invalidKeyResponse.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        var invalidBody = await invalidKeyResponse.Content.ReadAsStringAsync();
        using (var doc = JsonDocument.Parse(invalidBody))
        {
            doc.RootElement.TryGetProperty("correlationId", out var correlationIdProp).Should().BeTrue();
            correlationIdProp.GetString().Should().NotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public async Task AuthLogin_WhenRateLimitingEnabled_ShouldReturn429ProblemDetailsOnThirdRapidRequest()
    {
        using var rateLimitedFactory = new MesWebApplicationFactory(
            enableRateLimiting: true,
            authPermitLimitPerMinute: 2);
        using var client = rateLimitedFactory.CreateClient();

        var loginPayload = new LoginRequest("admin", "Admin123!");

        var first = await client.PostAsJsonAsync("/api/auth/login", loginPayload, IntegrationTestHelpers.JsonOptions);
        var second = await client.PostAsJsonAsync("/api/auth/login", loginPayload, IntegrationTestHelpers.JsonOptions);
        var third = await client.PostAsJsonAsync("/api/auth/login", loginPayload, IntegrationTestHelpers.JsonOptions);

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        third.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        third.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }
}
