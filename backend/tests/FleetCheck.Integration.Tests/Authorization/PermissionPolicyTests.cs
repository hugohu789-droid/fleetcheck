using System.Security.Claims;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Authorization;

/// <summary>
/// SPEC 3.2: the back end is the real gate. Every permission code is an authorization policy of the
/// same name, met only by a signed-in user whose token carries that permission.
/// </summary>
public class PermissionPolicyTests
{
    [Fact]
    public async Task EachPermissionPolicyIsMetOnlyByAUserWithThatPermission()
    {
        await using var factory = new ApiFactory("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none");
        var authorization = factory.Services.GetRequiredService<IAuthorizationService>();

        foreach (var code in Permissions.All.Select(p => p.Code))
        {
            var other = Permissions.All.First(p => p.Code != code).Code;

            Assert.True((await authorization.AuthorizeAsync(SignedIn(code), code)).Succeeded, $"{code}: holder refused");
            Assert.False((await authorization.AuthorizeAsync(SignedIn(other), code)).Succeeded, $"{code}: user without it allowed");
            Assert.False((await authorization.AuthorizeAsync(Anonymous(code), code)).Succeeded, $"{code}: anonymous allowed");
        }
    }

    [Fact]
    public async Task AnUnknownPolicyNameIsNotAPolicy()
    {
        await using var factory = new ApiFactory("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none");
        var policies = factory.Services.GetRequiredService<IAuthorizationPolicyProvider>();

        Assert.Null(await policies.GetPolicyAsync("vehicle:delete_everything"));
    }

    private static ClaimsPrincipal SignedIn(string permission) =>
        new(new ClaimsIdentity([new Claim(ClaimNames.Permission, permission)], authenticationType: "Test"));

    // The claim without an authenticated identity, as a forged or unsigned token would be read.
    private static ClaimsPrincipal Anonymous(string permission) =>
        new(new ClaimsIdentity([new Claim(ClaimNames.Permission, permission)]));
}
