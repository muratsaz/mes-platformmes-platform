using MesPlatform.Domain.Common;

namespace MesPlatform.Domain.Entities;

public class DowntimeReason : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public bool IsPlanned { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<DowntimeEvent> DowntimeEvents { get; set; } = new List<DowntimeEvent>();
}
