using MesPlatform.Domain.Common;

namespace MesPlatform.Domain.Entities;

public class ProductionLine : BaseEntity
{
    public int PlantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string SectorType { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public Plant Plant { get; set; } = null!;
    public ICollection<Machine> Machines { get; set; } = new List<Machine>();
    public ICollection<User> AssignedOperators { get; set; } = new List<User>();
}
