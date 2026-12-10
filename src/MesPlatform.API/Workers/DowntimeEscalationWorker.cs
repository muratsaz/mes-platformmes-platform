using MesPlatform.Application.Common.Interfaces;

namespace MesPlatform.API.Workers;

public sealed class DowntimeEscalationWorker : BackgroundService
{
    private const string SectionName = "DowntimeMonitoring";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DowntimeEscalationWorker> _logger;

    public DowntimeEscalationWorker(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<DowntimeEscalationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var section = _configuration.GetSection(SectionName);
        var enabled = section.GetValue("Enabled", true);
        if (!enabled)
        {
            _logger.LogInformation("DowntimeEscalationWorker is disabled via configuration.");
            return;
        }

        var intervalSeconds = Math.Max(5, section.GetValue("IntervalSeconds", 30));
        _logger.LogInformation(
            "DowntimeEscalationWorker started with interval {IntervalSeconds}s.",
            intervalSeconds);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }

                using var scope = _scopeFactory.CreateScope();
                var alertService = scope.ServiceProvider.GetRequiredService<IAlertService>();

                var escalated = await alertService.EvaluateExtendedDowntimesAsync(stoppingToken);
                if (escalated.Count > 0)
                {
                    _logger.LogWarning(
                        "DowntimeEscalationWorker escalated {Count} extended downtime alert(s).",
                        escalated.Count);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while evaluating extended downtimes.");
            }
        }

        _logger.LogInformation("DowntimeEscalationWorker stopped.");
    }
}
