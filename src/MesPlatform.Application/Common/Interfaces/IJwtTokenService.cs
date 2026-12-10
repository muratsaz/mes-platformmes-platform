using MesPlatform.Domain.Entities;

namespace MesPlatform.Application.Common.Interfaces;

public interface IJwtTokenService
{
    string GenerateAccessToken(User user);
    string GenerateRefreshToken();
    DateTime GetAccessTokenExpiryUtc();
}
