using MesPlatform.Domain.Common;

namespace MesPlatform.Domain.Entities;

public class DowntimeEvent : BaseEntity
{
    public int MachineId { get; set; }
    public int? WorkOrderId { get; set; }
    public int? ShiftId { get; set; }
    public int? DowntimeReasonId { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public int? DurationSeconds { get; set; }
    public string? Notes { get; set; }
    public int? AssignedByUserId { get; set; }

    public Machine Machine { get; set; } = null!;
    public WorkOrder? WorkOrder { get; set; }
    public Shift? Shift { get; set; }
    public DowntimeReason? DowntimeReason { get; set; }
    public User? AssignedByUser { get; set; }
}
