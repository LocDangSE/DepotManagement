using System.Reflection;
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
}
