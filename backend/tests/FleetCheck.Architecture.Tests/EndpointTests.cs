using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Architecture.Tests;

/// <summary>docs/backend.md, Endpoints and Application layer.</summary>
public class EndpointTests
{
    private static IEnumerable<Type> Controllers =>
        Layers.Api.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t));

    // Actions: public instance methods declared on the controller itself, without [NonAction].
    private static IEnumerable<MethodInfo> Actions =>
        Controllers.SelectMany(c => c.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null);

    [Fact]
    public void EveryActionNamesAPermissionPolicyOrIsAnonymous()
    {
        var violations = Actions
            .Where(a => !HasPolicy(a) && !IsAnonymous(a))
            .Select(a => $"{a.DeclaringType!.Name}.{a.Name}") // DeclaringType: actions are declared on a controller class.
            .ToList();

        Assert.True(violations.Count == 0,
            "Every action needs [Authorize(Policy = \"<permission>\")] or [AllowAnonymous] with a comment saying why "
            + "(CLAUDE.md, docs/backend.md):\n  " + string.Join("\n  ", violations));
    }

    [Fact]
    public void NoActionReturnsADomainType()
    {
        var violations = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var action in Actions)
        {
            var returned = new List<Type> { action.ReturnType };
            returned.AddRange(action.GetCustomAttributes<ProducesResponseTypeAttribute>().Select(p => p.Type));

            foreach (var domainType in returned.SelectMany(t => DomainTypesReachableFrom(t, [])))
            {
                violations.Add($"{action.DeclaringType!.Name}.{action.Name} returns {domainType.FullName}"); // DeclaringType: see above.
            }
        }

        Assert.True(violations.Count == 0,
            "Endpoints return DTO records, never Domain entities or other Domain types (docs/backend.md):\n  "
            + string.Join("\n  ", violations));
    }

    private static bool HasPolicy(MethodInfo action) =>
        action.GetCustomAttributes<AuthorizeAttribute>().Concat(action.DeclaringType!.GetCustomAttributes<AuthorizeAttribute>()) // DeclaringType: see above.
            .Any(a => !string.IsNullOrWhiteSpace(a.Policy));

    private static bool IsAnonymous(MethodInfo action) =>
        action.GetCustomAttribute<AllowAnonymousAttribute>() is not null
        || action.DeclaringType!.GetCustomAttribute<AllowAnonymousAttribute>() is not null; // DeclaringType: see above.

    // Walks generic arguments (Task<ActionResult<PagedResult<T>>>), arrays and the public properties
    // of the project's own types (DTOs), so a Domain type nested in a DTO is found too.
    private static IEnumerable<Type> DomainTypesReachableFrom(Type type, HashSet<Type> seen)
    {
        if (!seen.Add(type))
        {
            yield break;
        }

        if (type.Assembly == Layers.Domain)
        {
            yield return type;
            yield break;
        }

        var inner = type.IsArray ? [type.GetElementType()!] : type.GetGenericArguments(); // GetElementType: never null for an array.
        if (type.Assembly == Layers.Application || type.Assembly == Layers.Api)
        {
            inner = [.. inner, .. type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.PropertyType)];
        }

        foreach (var found in inner.SelectMany(t => DomainTypesReachableFrom(t, seen)))
        {
            yield return found;
        }
    }
}
