using System.Reflection;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// SPEC 7.1 rule 1 and CLAUDE.md: the tenant comes from the token (ICurrentTenant), never from a
/// request body, query string or route. So no action takes a tenantId parameter, and no type a
/// request or response is made of has a TenantId property.
/// </summary>
public class TenantInputTests
{
    private const string _tenantId = "TenantId";

    private static IEnumerable<MethodInfo> Actions =>
        Layers.Api.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t))
            .SelectMany(c => c.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null);

    [Fact]
    public void NoActionTakesATenantIdParameter()
    {
        var violations = Actions
            .SelectMany(a => a.GetParameters()
                .Where(p => string.Equals(p.Name, _tenantId, StringComparison.OrdinalIgnoreCase))
                .Select(p => $"{a.DeclaringType!.Name}.{a.Name}({p.Name})")) // DeclaringType: actions are declared on a controller class.
            .ToList();

        Assert.True(violations.Count == 0,
            "The tenant comes from the token, never from the route or query string (SPEC 7.1 rule 1):\n  "
            + string.Join("\n  ", violations));
    }

    [Fact]
    public void NoRequestOrResponseTypeHasATenantIdProperty()
    {
        // Every type an action takes or returns, walked through generics, arrays and properties, plus
        // every Application type named as a DTO, request or command, used by an endpoint or not yet.
        var types = new HashSet<Type>();
        foreach (var action in Actions)
        {
            Collect(action.ReturnType, types);
            foreach (var produces in action.GetCustomAttributes<ProducesResponseTypeAttribute>())
            {
                Collect(produces.Type, types);
            }

            foreach (var parameter in action.GetParameters())
            {
                Collect(parameter.ParameterType, types);
            }
        }

        foreach (var type in Layers.Application.GetTypes().Where(IsNamedAsRequestOrResponse))
        {
            Collect(type, types);
        }

        var violations = types
            .Where(t => t.Assembly == Layers.Application || t.Assembly == Layers.Api)
            .Where(t => t.GetProperty(_tenantId, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase) is not null)
            .Select(t => t.FullName)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.True(violations.Count == 0,
            "DTOs must not have a TenantId property; the tenant comes from ICurrentTenant (SPEC 7.1 rule 1, CLAUDE.md):\n  "
            + string.Join("\n  ", violations));
    }

    private static bool IsNamedAsRequestOrResponse(Type type) =>
        type.Name.EndsWith("Dto", StringComparison.Ordinal)
        || type.Name.EndsWith("Request", StringComparison.Ordinal)
        || type.Name.EndsWith("Response", StringComparison.Ordinal)
        || type.Name.EndsWith("Command", StringComparison.Ordinal);

    private static void Collect(Type type, HashSet<Type> seen)
    {
        if (!seen.Add(type))
        {
            return;
        }

        var inner = type.IsArray ? [type.GetElementType()!] : type.GetGenericArguments(); // GetElementType: never null for an array.
        if (type.Assembly == Layers.Application || type.Assembly == Layers.Api)
        {
            inner = [.. inner, .. type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.PropertyType)];
        }

        foreach (var next in inner)
        {
            Collect(next, seen);
        }
    }
}
