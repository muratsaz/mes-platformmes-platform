using MesPlatform.Domain.Common;
using MesPlatform.Domain.Enums;

namespace MesPlatform.Domain.Entities;

public class Alert : BaseEntity
{
    public int MachineId { get; set; }
    public AlertType AlertType { get; set; }
    public AlertSeverity Severity { get; set; }
    public AlertStatus Status { get; set; } = AlertStatus.Active;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public decimal? TriggeredValue { get; set; }
    public decimal? ThresholdValue { get; set; }
    public DateTime? AcknowledgedAtUtc { get; set; }
    public int? AcknowledgedByUserId { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public int? ResolvedByUserId { get; set; }

    public Machine Machine { get; set; } = null!;
    public User? AcknowledgedByUser { get; set; }
    public User? ResolvedByUser { get; set; }
}
