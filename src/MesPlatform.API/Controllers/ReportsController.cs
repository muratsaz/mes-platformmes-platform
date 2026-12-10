using System.Globalization;
using System.Text;
using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MesPlatform.API.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize]
public sealed class ReportsController : ControllerBase
{
    private readonly IMachineService _machineService;
    private readonly IOeeService _oeeService;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _dateTime;

    public ReportsController(
        IMachineService machineService,
        IOeeService oeeService,
        ICurrentUserService currentUser,
        IDateTimeProvider dateTime)
    {
        _machineService = machineService;
        _oeeService = oeeService;
        _currentUser = currentUser;
        _dateTime = dateTime;
    }

    [HttpGet("oee/export")]
    [Produces("text/csv")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ExportOee(
        [FromQuery] string format = "csv",
        [FromQuery] DateTime? fromUtc = null,
        [FromQuery] DateTime? toUtc = null,
        [FromQuery] int? plantId = null,
        [FromQuery] int? productionLineId = null,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException("Şu an yalnızca 'csv' formatı desteklenmektedir.");
        }

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue
            && productionLineId.HasValue
            && productionLineId.Value != _currentUser.AssignedProductionLineId.Value)
        {
            throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki OEE raporlarını dışa aktarabilir.");
        }

        var machines = await _machineService.GetAllAsync(
            plantId,
            productionLineId,
            status: null,
            cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("MachineCode,MachineName,ProductionLine,FromUtc,ToUtc,PlannedTimeSec,OperatingTimeSec,UnplannedDowntimeSec,GoodCount,ScrapCount,AvailabilityPct,PerformancePct,QualityPct,OeePct");

        var culture = CultureInfo.InvariantCulture;

        foreach (var machine in machines)
        {
            var report = await _oeeService.GetMachineOeeAsync(
                machine.Id,
                fromUtc,
                toUtc,
                cancellationToken);

            var m = report.Metrics;
            sb.Append(EscapeCsv(report.MachineCode)).Append(',');
            sb.Append(EscapeCsv(report.MachineName)).Append(',');
            sb.Append(EscapeCsv(report.ProductionLineName)).Append(',');
            sb.Append(report.FromUtc.ToString("O", culture)).Append(',');
            sb.Append(report.ToUtc.ToString("O", culture)).Append(',');
            sb.Append(Math.Round(m.PlannedTimeSeconds, 2).ToString(culture)).Append(',');
            sb.Append(Math.Round(m.ActualRunTimeSeconds, 2).ToString(culture)).Append(',');
            sb.Append(Math.Round(m.UnplannedDowntimeSeconds, 2).ToString(culture)).Append(',');
            sb.Append(m.GoodCount.ToString(culture)).Append(',');
            sb.Append(m.ScrapCount.ToString(culture)).Append(',');
            sb.Append(m.AvailabilityPercent.ToString(culture)).Append(',');
            sb.Append(m.PerformancePercent.ToString(culture)).Append(',');
            sb.Append(m.QualityPercent.ToString(culture)).Append(',');
            sb.AppendLine(m.OeePercent.ToString(culture));
        }

        var utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        var preamble = utf8Bom.GetPreamble();
        var body = utf8Bom.GetBytes(sb.ToString());
        var bytes = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, bytes, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, bytes, preamble.Length, body.Length);

        var fileName = $"oee-report-{_dateTime.UtcNow:yyyyMMdd-HHmm}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value.Contains(',') || value.Contains('"') || value.Contains('\r') || value.Contains('\n'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }
}
