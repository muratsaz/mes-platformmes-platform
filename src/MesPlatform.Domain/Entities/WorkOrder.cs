using MesPlatform.Domain.Common;
using MesPlatform.Domain.Enums;

namespace MesPlatform.Domain.Entities;

public class WorkOrder : BaseEntity
{
    public string OrderNumber { get; set; } = string.Empty;
    public int MachineId { get; set; }
    public int? ShiftId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int TargetQuantity { get; set; }
    public int ProducedQuantity { get; set; }
    public int ScrapQuantity { get; set; }
    public DateTime PlannedStartUtc { get; set; }
    public DateTime PlannedEndUtc { get; set; }
    public DateTime? ActualStartUtc { get; set; }
    public DateTime? ActualEndUtc { get; set; }
    public WorkOrderStatus Status { get; set; } = WorkOrderStatus.Planned;

    public Machine Machine { get; set; } = null!;
    public Shift? Shift { get; set; }
    public ICollection<MachineTelemetry> Telemetries { get; set; } = new List<MachineTelemetry>();
    public ICollection<DowntimeEvent> DowntimeEvents { get; set; } = new List<DowntimeEvent>();
}
