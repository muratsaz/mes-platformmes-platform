namespace MesPlatform.Application.Common.Interfaces;

public interface ICurrentUserService
{
    int? UserId { get; }
    string? Role { get; }
    int? AssignedProductionLineId { get; }
    bool IsOperator { get; }
}
