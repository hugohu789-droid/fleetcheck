using System.Reflection;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// SPEC 7.1 rule 2: <see cref="IPlatformQuery"/> reads every organisation's data, so it is for Super Admin
/// features only. Where IgnoreQueryFilters() may be called is checked by QueryFilterTests; this checks who
/// may use PlatformQuery: only Application handlers, and only from controller actions whose permission
/// policy no organisation role has. An anonymous or organisation-level endpoint reaching it fails.
/// </summary>
public class PlatformQueryCallerTests
{
    private const BindingFlags _members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    // Permissions that only a Platform-scope role grants (SPEC 3.2): an action behind one of these is
    // reachable only by a Super Admin.
    private static readonly HashSet<string> _platformOnly =
    [
        .. SystemRoles.All.Where(r => r.Scope == RoleScope.Platform).SelectMany(r => r.Permissions)
            .Except(SystemRoles.All.Where(r => r.Scope != RoleScope.Platform).SelectMany(r => r.Permissions)),
    ];

    private static IEnumerable<Type> AllTypes => Layers.All.SelectMany(a => a.GetTypes());

    [Fact]
    public void OnlyApplicationHandlersUsePlatformQuery()
    {
        var violations = Users(typeof(IPlatformQuery))
            .Where(t => !typeof(IPlatformQuery).IsAssignableFrom(t)) // The implementation itself.
            .Where(t => t.Namespace?.StartsWith(Layers.ApplicationNamespace, StringComparison.Ordinal) != true)
            .Select(t => t.FullName!)
            .ToList();

        Assert.True(violations.Count == 0,
            "Only Application handlers may take IPlatformQuery (SPEC 7.1 rule 2):\n  " + string.Join("\n  ", violations));
    }

    [Fact]
    public void HandlersUsingPlatformQueryAreReachedOnlyFromSuperAdminOnlyActions()
    {
        var violations = new List<string>();
        var handlers = Users(typeof(IPlatformQuery))
            .Where(t => !typeof(IPlatformQuery).IsAssignableFrom(t))
            .Where(t => t.Namespace?.StartsWith(Layers.ApplicationNamespace, StringComparison.Ordinal) == true);

        foreach (var handler in handlers)
        {
            foreach (var user in Users(handler))
            {
                if (!typeof(ControllerBase).IsAssignableFrom(user))
                {
                    // A handler chained into another type could hide the endpoint that reaches it.
                    violations.Add($"{user.FullName} takes {handler.Name}, which uses IPlatformQuery; only controllers may.");
                    continue;
                }

                violations.AddRange(Actions(user).Where(a => !IsSuperAdminOnly(a)).Select(a => $"{user.Name}.{a.Name} reaches {handler.Name}"));
            }

            // [FromServices] on a single action, in a controller that does not take it in its constructor.
            violations.AddRange(AllTypes.Where(t => typeof(ControllerBase).IsAssignableFrom(t))
                .SelectMany(Actions)
                .Where(a => a.GetParameters().Any(p => p.ParameterType == handler) && !IsSuperAdminOnly(a))
                .Select(a => $"{a.DeclaringType!.Name}.{a.Name} reaches {handler.Name}"));
        }

        Assert.True(violations.Count == 0,
            "A handler that uses IPlatformQuery may only be reached from actions with a Super Admin-only permission policy "
            + $"({string.Join(", ", _platformOnly.Order(StringComparer.Ordinal))}) and no [AllowAnonymous]:\n  "
            + string.Join("\n  ", violations.Distinct()));
    }

    [Fact]
    public void SomePermissionsAreSuperAdminOnly()
    {
        // If every platform permission were also granted to an organisation role, no action could use
        // PlatformQuery and the test above would pass for the wrong reason.
        Assert.NotEmpty(_platformOnly);
    }

    // Types that take the service in a constructor or hold it in a field (primary constructors capture
    // into fields).
    private static IEnumerable<Type> Users(Type service) =>
        AllTypes.Where(t => t.IsClass
            && (t.GetConstructors(_members).Any(c => c.GetParameters().Any(p => p.ParameterType == service))
                || t.GetFields(_members).Any(f => f.FieldType == service)));

    private static IEnumerable<MethodInfo> Actions(Type controller) =>
        controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null);

    private static bool IsSuperAdminOnly(MethodInfo action)
    {
        var controller = action.DeclaringType!;
        if (action.GetCustomAttribute<AllowAnonymousAttribute>() is not null || controller.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
        {
            return false;
        }

        // Policies on the action and the controller all apply, so one Super Admin-only policy is enough.
        return action.GetCustomAttributes<AuthorizeAttribute>().Concat(controller.GetCustomAttributes<AuthorizeAttribute>())
            .Any(a => a.Policy is not null && _platformOnly.Contains(a.Policy));
    }
}
