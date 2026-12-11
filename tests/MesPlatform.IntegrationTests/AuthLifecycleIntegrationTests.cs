using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using MesPlatform.Application.DTOs.Auth;
using MesPlatform.IntegrationTests.Infrastructure;

namespace MesPlatform.IntegrationTests;

public sealed class AuthLifecycleIntegrationTests : IClassFixture<MesWebApplicationFactory>
{
    private readonly MesWebApplicationFactory _factory;

    public AuthLifecycleIntegrationTests(MesWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Login_Refresh_ReuseOldRefresh_And_Me_ShouldFollowFullTokenLifecycle()
    {
        using var client = _factory.CreateClient();

        // 1. Login -> 200 OK, valid tokens and Admin user
        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("admin", "Admin123!"),
            IntegrationTestHelpers.JsonOptions);

        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginBody = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>(IntegrationTestHelpers.JsonOptions);
        loginBody.Should().NotBeNull();
        loginBody!.AccessToken.Should().NotBeNullOrWhiteSpace();
        loginBody.RefreshToken.Should().NotBeNullOrWhiteSpace();
        loginBody.User.Username.Should().Be("admin");
        loginBody.User.RoleName.Should().Be("Admin");

        var initialRefreshToken = loginBody.RefreshToken;

        // 2. Refresh -> 200 OK, rotated tokens
        var refreshResponse = await client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshTokenRequest(initialRefreshToken),
            IntegrationTestHelpers.JsonOptions);

        refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var refreshBody = await refreshResponse.Content.ReadFromJsonAsync<AuthResponse>(IntegrationTestHelpers.JsonOptions);
        refreshBody.Should().NotBeNull();
        refreshBody!.AccessToken.Should().NotBeNullOrWhiteSpace();
        refreshBody.RefreshToken.Should().NotBeNullOrWhiteSpace();
        refreshBody.RefreshToken.Should().NotBe(initialRefreshToken);

        // 3. Re-using OLD refresh token -> 401 Unauthorized (RFC 7807 problem+json)
        var reuseResponse = await client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshTokenRequest(initialRefreshToken),
            IntegrationTestHelpers.JsonOptions);

        reuseResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        reuseResponse.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        // 4. GET /api/auth/me with the newly issued AccessToken -> 200 OK
        using var authedClient = _factory.CreateClient();
        authedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", refreshBody.AccessToken);

        var meResponse = await authedClient.GetAsync("/api/auth/me");
        meResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var meBody = await meResponse.Content.ReadFromJsonAsync<UserDto>(IntegrationTestHelpers.JsonOptions);
        meBody.Should().NotBeNull();
        meBody!.Username.Should().Be("admin");
        meBody.RoleName.Should().Be("Admin");
    }
}
