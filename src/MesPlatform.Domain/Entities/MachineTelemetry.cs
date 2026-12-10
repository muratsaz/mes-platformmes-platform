using MesPlatform.Domain.Enums;

namespace MesPlatform.Domain.Entities;

public class MachineTelemetry
{
    public long Id { get; set; }
    public int MachineId { get; set; }
    public int? WorkOrderId { get; set; }
    public DateTime Timestamp { get; set; }
    public MachineStatus Status { get; set; }
    public decimal Speed { get; set; }
    public decimal Temperature { get; set; }
    public int GoodCountDelta { get; set; }
    public int ScrapCountDelta { get; set; }

    public Machine Machine { get; set; } = null!;
    public WorkOrder? WorkOrder { get; set; }
}
