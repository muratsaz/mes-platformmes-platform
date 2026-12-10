using MesPlatform.Application.Common.Interfaces;

namespace MesPlatform.Infrastructure.Services;

public class SystemDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
}
