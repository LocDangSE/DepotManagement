using LocDang_DepotManagement.Application.Interfaces;
using LocDang_DepotManagement.Application.Services;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace LocDang_DepotManagement.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddAutoMapper(typeof(DependencyInjection).Assembly);
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        
        // Explicit Factory Registrations for CQRS Facade Services (using MediatR ISender)
        services.AddScoped<IYardService>(sp => new YardService(sp.GetRequiredService<ISender>()));
        services.AddScoped<ILifecycleService>(sp => new LifecycleService(sp.GetRequiredService<ISender>()));
        services.AddScoped<IRelocationService>(sp => new RelocationService(sp.GetRequiredService<ISender>()));

        services.AddScoped<IPlacementService, PlacementService>();
        services.AddScoped<IContainerService, ContainerService>();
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
