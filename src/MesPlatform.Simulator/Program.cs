using MesPlatform.Simulator.Options;
using MesPlatform.Simulator.Services;
using MesPlatform.Simulator.Workers;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<SimulatorOptions>(
    builder.Configuration.GetSection(SimulatorOptions.SectionName));

builder.Services.AddHttpClient<MesApiClient>((serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IOptions<SimulatorOptions>>().Value;
    client.BaseAddress = new Uri(options.ApiBaseUrl);
    client.DefaultRequestHeaders.Add("X-Simulator-ApiKey", options.ApiKey);
    client.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.AddHostedService<TelemetrySimulatorWorker>();

var host = builder.Build();
host.Run();
