using MesPlatform.Infrastructure.Persistence;
using MesPlatform.Infrastructure.Persistence.Seed;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace MesPlatform.IntegrationTests.Infrastructure;

public sealed class MesWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string TestSimulatorApiKey = "TestSimulatorApiKey_2026!";

    private readonly SqliteConnection _connection;
    private readonly bool _enableRateLimiting;
    private readonly int _authPermitLimitPerMinute;

    public MesWebApplicationFactory()
        : this(enableRateLimiting: false, authPermitLimitPerMinute: 15)
    {
    }

    internal MesWebApplicationFactory(
        bool enableRateLimiting,
        int authPermitLimitPerMinute = 15)
    {
        _enableRateLimiting = enableRateLimiting;
        _authPermitLimitPerMinute = authPermitLimitPerMinute;

        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, configBuilder) =>
        {
            configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AutoMigrateAndSeed"] = "false",
                ["DowntimeMonitoring:Enabled"] = "false",
                ["RateLimiting:Enabled"] = _enableRateLimiting.ToString().ToLowerInvariant(),
                ["RateLimiting:AuthPermitLimitPerMinute"] = _authPermitLimitPerMinute.ToString(),
                ["SimulatorSettings:ApiKey"] = TestSimulatorApiKey
            });
        });

        builder.ConfigureServices(services =>
        {
            var dbDescriptors = services
                .Where(d =>
                    d.ServiceType == typeof(DbContextOptions<MesDbContext>) ||
                    d.ServiceType == typeof(DbContextOptions) ||
                    (d.ServiceType.IsGenericType &&
                     d.ServiceType.GetGenericTypeDefinition().Name.StartsWith("IDbContextOptionsConfiguration", StringComparison.Ordinal) &&
                     d.ServiceType.GenericTypeArguments.Length == 1 &&
                     d.ServiceType.GenericTypeArguments[0] == typeof(MesDbContext)))
                .ToList();

            foreach (var descriptor in dbDescriptors)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<MesDbContext>(options =>
                options.UseSqlite(_connection));

            services.PostConfigure<HealthCheckServiceOptions>(options =>
            {
                var sqlServerCheck = options.Registrations.FirstOrDefault(r =>
                    string.Equals(r.Name, "sqlserver", StringComparison.OrdinalIgnoreCase));

                if (sqlServerCheck is not null)
                {
                    options.Registrations.Remove(sqlServerCheck);
                }
            });
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MesDbContext>();
        db.Database.EnsureCreated();
        MesDbSeeder.SeedAsync(db).GetAwaiter().GetResult();

        return host;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Close();
            _connection.Dispose();
        }
    }
}
