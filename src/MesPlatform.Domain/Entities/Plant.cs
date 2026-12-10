using MesPlatform.Domain.Common;

namespace MesPlatform.Domain.Entities;

public class Plant : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<ProductionLine> ProductionLines { get; set; } = new List<ProductionLine>();
}
