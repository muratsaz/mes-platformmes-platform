using System.Reflection;
using FluentValidation;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace MesPlatform.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IPlantService, PlantService>();
        services.AddScoped<IProductionLineService, ProductionLineService>();
        services.AddScoped<IMachineService, MachineService>();
        services.AddScoped<IShiftService, ShiftService>();
        services.AddScoped<IDowntimeReasonService, DowntimeReasonService>();
        services.AddScoped<IWorkOrderService, WorkOrderService>();
        services.AddScoped<ITelemetryService, TelemetryService>();
        services.AddScoped<IDowntimeService, DowntimeService>();
        services.AddScoped<IAlertService, AlertService>();
        services.AddScoped<IOeeService, OeeService>();
        services.AddScoped<IDashboardService, DashboardService>();

        return services;
    }
}
