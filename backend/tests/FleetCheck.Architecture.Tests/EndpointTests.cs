using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Architecture.Tests;

/// <summary>docs/backend.md, Endpoints and Application layer.</summary>
public class EndpointTests
{
    // Endpoints any signed-in user calls about their own account, where no permission code fits: plain
    // [Authorize] (a valid token) and nothing more. Each entry is "Controller.Action" with the reason
    // (docs/backend.md, Endpoints). Keep it short: anything about other records needs a permission.
    private static readonly Dictionary<string, string> _signedInOnlyAllowList = new()
    {
        ["AuthController.Me"] = "Every signed-in user loads their own account and permissions to build the app (I1, login and access token).",
        ["AuthController.Logout"] = "Every signed-in user ends their own session; it revokes only their own refresh token (FR-A3).",
        ["AuthController.ChangePassword"] = "Every signed-in account changes its own password; the account comes from the access token, never the request (FR-A3).",
        ["MyLicenceController.Get"] = "A driver reads their own licence date; the driver is the one linked to the token's user (specs/vehicles.md, driver licences).",
        ["MyLicenceController.Set"] = "A driver changes their own licence date, and no other's; found as for Get (specs/vehicles.md, driver licences).",
        ["PermissionsController.List"] = "The permission catalogue, the same for everyone and no organisation's data; the role editor draws it (specs/roles-and-permissions.md, 3.4).",
    };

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
            .Where(a => !HasPolicy(a) && !IsAnonymous(a) && !IsAllowListedSignedInOnly(a))
            .Select(Name)
            .ToList();

        Assert.True(violations.Count == 0,
            "Every action needs [Authorize(Policy = \"<permission>\")] or [AllowAnonymous] with a comment saying why, "
            + "or plain [Authorize] and an entry on the signed-in-only allow-list (CLAUDE.md, docs/backend.md):\n  "
            + string.Join("\n  ", violations));
    }

    [Fact]
    public void EverySignedInOnlyAllowListEntryIsAnActionWithPlainAuthorize()
    {
        // A stale entry would quietly let a future action of that name through; an entry that is anonymous
        // or has a policy does not belong on the list.
        var actions = Actions.ToDictionary(Name);
        var violations = _signedInOnlyAllowList.Keys
            .Where(name => !actions.TryGetValue(name, out var action) || IsAnonymous(action) || HasPolicy(action) || !HasAuthorize(action))
            .ToList();

        Assert.True(violations.Count == 0,
            "Signed-in-only allow-list entries must name an existing action with [Authorize], no policy and no [AllowAnonymous]:\n  "
            + string.Join("\n  ", violations));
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

    private static bool HasAuthorize(MethodInfo action) =>
        action.GetCustomAttributes<AuthorizeAttribute>().Any()
        || action.DeclaringType!.GetCustomAttributes<AuthorizeAttribute>().Any(); // DeclaringType: see above.

    private static bool IsAllowListedSignedInOnly(MethodInfo action) =>
        _signedInOnlyAllowList.ContainsKey(Name(action)) && HasAuthorize(action);

    // DeclaringType: actions are declared on a controller class.
    private static string Name(MethodInfo action) => $"{action.DeclaringType!.Name}.{action.Name}";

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
