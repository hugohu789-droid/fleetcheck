using System.Reflection;
using FleetCheck.Application.Authorization;
using FleetCheck.Domain.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetCheck.Architecture.Tests;

/// <summary>
/// SPEC 3.2: endpoints are guarded by permission codes. A policy name that is not a code in the
/// catalogue (a typo, a code not yet seeded) would fail only at run time, so it fails here.
/// </summary>
public class PermissionPolicyNameTests
{
    [Fact]
    public void EveryPolicyAnEndpointNamesIsAPermissionCode()
    {
        var codes = Permissions.All.Select(p => p.Code).ToHashSet(StringComparer.Ordinal);
        var controllers = Layers.Api.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t));

        var violations = controllers
            .SelectMany(c => c.GetCustomAttributes<AuthorizeAttribute>().Select(a => (Where: c.Name, a.Policy))
                .Concat(c.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .SelectMany(m => m.GetCustomAttributes<AuthorizeAttribute>().Select(a => (Where: $"{c.Name}.{m.Name}", a.Policy)))))
            .Where(a => a.Policy is not null && !codes.Contains(a.Policy))
            .Select(a => $"{a.Where}: \"{a.Policy}\"")
            .ToList();

        Assert.True(violations.Count == 0,
            "Policies must be permission codes from Application/Authorization/Permissions.cs:\n  " + string.Join("\n  ", violations));
    }

    [Fact]
    public void PermissionCodesAreUniqueAndWellFormed()
    {
        var codes = Permissions.All.Select(p => p.Code).ToList();

        Assert.Equal(codes.Count, codes.Distinct(StringComparer.Ordinal).Count());
        Assert.All(codes, code => Assert.Matches("^[a-z_]+:[a-z_]+$", code));
        Assert.All(Permissions.All, p => Assert.False(string.IsNullOrWhiteSpace(p.Description), p.Code));
    }

    [Fact]
    public void TheTemplatesKeepTheRulesTheRoleEditorApplies()
    {
        Assert.All(SystemRoles.All.Where(r => r.Scope == RoleScope.Organisation), role =>
        {
            Assert.All(role.Permissions, code => Assert.True(RolePermissionRules.IsOrganisationPermission(code), $"{role.Code}: {code}"));
            Assert.Null(RolePermissionRules.MissingView([.. role.Permissions]));
            Assert.Null(RolePermissionRules.Problem([.. role.Permissions], role.VehicleScope, role.Code == SystemRoles.OrgAdmin));
            // An organisation's own role can so never have a template's code (3.4).
            Assert.False(role.Code.StartsWith(OrganisationRole.OwnCodePrefix, StringComparison.Ordinal), role.Code);
        });
        Assert.All(Permissions.All, p => Assert.True(p.Requires is null || Permissions.ByCode.ContainsKey(p.Requires), p.Code));
    }

    [Fact]
    public void SystemRolesGrantOnlyCatalogueCodes()
    {
        var codes = Permissions.All.Select(p => p.Code).ToHashSet(StringComparer.Ordinal);

        Assert.All(SystemRoles.All.SelectMany(r => r.Permissions.Select(p => (r.Code, Permission: p))),
            grant => Assert.True(codes.Contains(grant.Permission), $"{grant.Code} grants unknown {grant.Permission}"));
    }
}
