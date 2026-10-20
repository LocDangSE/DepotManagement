using LocDang_DepotManagement.Application.Interfaces;
using LocDang_DepotManagement.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LocDang_DepotManagement.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddAutoMapper(typeof(DependencyInjection).Assembly);
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IYardService, YardService>();
        services.AddScoped<IPlacementService, PlacementService>();
        services.AddScoped<IContainerService, ContainerService>();
        services.AddScoped<ILifecycleService, LifecycleService>();
        services.AddScoped<IRelocationService, RelocationService>();
        services.AddScoped<IDeliveryOrderService, DeliveryOrderService>();
        services.AddScoped<ILineOperatorService, LineOperatorService>();
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        return services;
    }
}

internal sealed class SystemDateTimeProvider : IDateTimeProvider
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
