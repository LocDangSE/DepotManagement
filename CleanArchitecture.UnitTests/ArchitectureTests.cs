using System.Reflection;
using LocDang_DepotManagement.Application;
using LocDang_DepotManagement.Application.Interfaces;
using LocDang_DepotManagement.Application.Services;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CleanArchitecture.UnitTests;

public sealed class ArchitectureTests
{
    [Fact]
    public void DomainTypes_DoNotReferenceOuterLayers()
    {
        var domainAssembly = typeof(CleanArchitecture.Domain.DomainException).Assembly;
        var forbidden = new[] { "CleanArchitecture.Application", "CleanArchitecture.Infrastructure", "CleanArchitecture.Web" };
        Assert.DoesNotContain(domainAssembly.GetReferencedAssemblies(), assembly => forbidden.Contains(assembly.Name));
        foreach (var type in domainAssembly.GetTypes().Where(type => type.Namespace?.StartsWith("CleanArchitecture.Domain", StringComparison.Ordinal) == true))
        {
            var dependencies = type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                .SelectMany(member => member switch
                {
                    MethodInfo method => new[] { method.ReturnType }.Concat(method.GetParameters().Select(parameter => parameter.ParameterType)),
                    PropertyInfo property => new[] { property.PropertyType },
                    FieldInfo field => new[] { field.FieldType },
                    _ => Enumerable.Empty<Type>()
                });
            Assert.DoesNotContain(dependencies, dependency => forbidden.Any(layer => dependency.FullName?.StartsWith(layer, StringComparison.Ordinal) == true));
        }
    }

    [Fact]
    public void ApplicationTypes_DoNotReferenceInfrastructureOrWeb()
    {
        var appAssembly = typeof(LocDang_DepotManagement.Application.Services.YardService).Assembly;
        var forbidden = new[] { "CleanArchitecture.Infrastructure", "CleanArchitecture.Web" };
        var appTypes = appAssembly.GetTypes()
            .Where(type => type.Namespace?.StartsWith("LocDang_DepotManagement.Application", StringComparison.Ordinal) == true);

        foreach (var type in appTypes)
        {
            var dependencies = type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                .SelectMany(member => member switch
                {
                    MethodInfo method => new[] { method.ReturnType }.Concat(method.GetParameters().Select(parameter => parameter.ParameterType)),
                    PropertyInfo property => new[] { property.PropertyType },
                    FieldInfo field => new[] { field.FieldType },
                    ConstructorInfo ctor => ctor.GetParameters().Select(parameter => parameter.ParameterType),
                    _ => Enumerable.Empty<Type>()
                })
                .Where(dep => dep != typeof(void));

            Assert.DoesNotContain(dependencies, dependency =>
                forbidden.Any(layer => dependency.FullName?.StartsWith(layer, StringComparison.Ordinal) == true));
        }
    }

    [Fact]
    public void DependencyInjection_RegistersCqrsServices_WithExplicitFactoryUsingSender()
    {
        var services = new ServiceCollection();
        services.AddApplication();
        services.AddSingleton<ISender, DummySender>();
        var sp = services.BuildServiceProvider();

        var yardService = sp.GetRequiredService<IYardService>();
        var lifecycleService = sp.GetRequiredService<ILifecycleService>();
        var relocationService = sp.GetRequiredService<IRelocationService>();

        Assert.NotNull(yardService);
        Assert.NotNull(lifecycleService);
        Assert.NotNull(relocationService);
        Assert.IsType<YardService>(yardService);
        Assert.IsType<LifecycleService>(lifecycleService);
        Assert.IsType<RelocationService>(relocationService);
    }

    private sealed class DummySender : ISender
    {
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            Task.FromResult(default(TResponse)!);

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest =>
            Task.CompletedTask;

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            Task.FromResult<object?>(null);

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }
}
