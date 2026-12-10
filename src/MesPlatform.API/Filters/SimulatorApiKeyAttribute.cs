using System.Security.Cryptography;
using System.Text;
using MesPlatform.Application.Common.Exceptions;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MesPlatform.API.Filters;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SimulatorApiKeyAttribute : Attribute, IAsyncActionFilter
{
    private const string ApiKeyHeaderName = "X-Simulator-ApiKey";
    private const string ApiKeyConfigPath = "SimulatorSettings:ApiKey";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated == true && user.IsInRole("Admin"))
        {
            await next();
            return;
        }

        var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var expectedApiKey = configuration[ApiKeyConfigPath];

        if (!string.IsNullOrEmpty(expectedApiKey)
            && context.HttpContext.Request.Headers.TryGetValue(ApiKeyHeaderName, out var providedHeaderValues))
        {
            var providedApiKey = providedHeaderValues.ToString();
            if (!string.IsNullOrEmpty(providedApiKey))
            {
                var expectedBytes = Encoding.UTF8.GetBytes(expectedApiKey);
                var providedBytes = Encoding.UTF8.GetBytes(providedApiKey);

                if (CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes))
                {
                    await next();
                    return;
                }
            }
        }

        throw new UnauthorizedException("Geçersiz veya eksik simülatör API anahtarı.");
    }
}
