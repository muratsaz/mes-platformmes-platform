using MesPlatform.Domain.Common;
using MesPlatform.Domain.Enums;

namespace MesPlatform.Domain.Entities;

public class Machine : BaseEntity
{
    public int ProductionLineId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string MachineType { get; set; } = string.Empty;
    public decimal IdealCycleTimeSeconds { get; set; }
    public decimal MaxTemperatureThreshold { get; set; }
    public decimal MinSpeedThreshold { get; set; }
    public int MaxDowntimeAlertMinutes { get; set; } = 15;
    public MachineStatus Status { get; set; } = MachineStatus.Idle;
    public bool IsActive { get; set; } = true;

    public ProductionLine ProductionLine { get; set; } = null!;
    public ICollection<WorkOrder> WorkOrders { get; set; } = new List<WorkOrder>();
    public ICollection<MachineTelemetry> Telemetries { get; set; } = new List<MachineTelemetry>();
    public ICollection<DowntimeEvent> DowntimeEvents { get; set; } = new List<DowntimeEvent>();
    public ICollection<Alert> Alerts { get; set; } = new List<Alert>();
}
