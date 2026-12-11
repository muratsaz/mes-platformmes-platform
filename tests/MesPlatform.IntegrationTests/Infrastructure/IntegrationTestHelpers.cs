using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MesPlatform.Application.DTOs.Auth;

namespace MesPlatform.IntegrationTests.Infrastructure;

public static class IntegrationTestHelpers
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<AuthResponse> LoginAsync(
        this MesWebApplicationFactory factory,
        string username,
        string password)
    {
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(username, password),
            JsonOptions);

        response.EnsureSuccessStatusCode();

        var authResponse = await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        return authResponse
            ?? throw new InvalidOperationException($"Failed to deserialize AuthResponse for user '{username}'.");
    }

    public static async Task<HttpClient> CreateAuthenticatedClientAsync(
        this MesWebApplicationFactory factory,
        string username,
        string password)
    {
        var auth = await factory.LoginAsync(username, password);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    public static Task<HttpClient> CreateAdminClientAsync(this MesWebApplicationFactory factory) =>
        factory.CreateAuthenticatedClientAsync("admin", "Admin123!");

    public static Task<HttpClient> CreateManagerClientAsync(this MesWebApplicationFactory factory) =>
        factory.CreateAuthenticatedClientAsync("manager", "Manager123!");

    public static Task<HttpClient> CreateOperatorClientAsync(this MesWebApplicationFactory factory) =>
        factory.CreateAuthenticatedClientAsync("operator", "Operator123!");
}
