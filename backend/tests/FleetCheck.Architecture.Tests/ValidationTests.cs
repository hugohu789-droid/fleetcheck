using System.Reflection;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// docs/backend.md, Validation: every request body is checked by a FluentValidation validator in
/// Application. Without one, the validation filter has nothing to run and the request reaches the
/// handler unchecked.
/// </summary>
public class ValidationTests
{
    [Fact]
    public void EveryRequestBodyTypeHasAValidatorInApplication()
    {
        var validated = Layers.Application.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValidator<>))
            .Select(i => i.GetGenericArguments()[0])
            .ToHashSet();

        var missing = Layers.Api.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t))
            .SelectMany(c => c.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null)
            // [FromServices] parameters are handlers taken from DI, not request data.
            .SelectMany(m => m.GetParameters()
                .Where(p => p.GetCustomAttribute<FromServicesAttribute>() is null)
                .Select(p => (Action: $"{m.DeclaringType!.Name}.{m.Name}", p.ParameterType)))
            // Request bodies are Application DTOs; IDs, cancellation tokens and the like are not.
            .Where(p => p.ParameterType.Namespace?.StartsWith(Layers.ApplicationNamespace, StringComparison.Ordinal) == true)
            .Where(p => !validated.Contains(p.ParameterType))
            .Select(p => $"{p.Action}: {p.ParameterType.Name}")
            .ToList();

        Assert.True(missing.Count == 0,
            "Request types with no AbstractValidator<T> in Application:\n  " + string.Join("\n  ", missing));
    }
}
