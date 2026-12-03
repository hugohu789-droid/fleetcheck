using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FleetCheck.Integration.Tests.Architecture;

/// <summary>
/// docs/backend.md: every endpoint requires a signed-in user unless it is marked [AllowAnonymous].
/// Checked on the app's real service configuration, which only the running host has.
/// </summary>
public class AuthorizationTests
{
    [Fact]
    public async Task FallbackPolicyRequiresAnAuthenticatedUser()
    {
        // No database is needed to read the authorization options.
        await using var factory = new ApiFactory("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none");

        var options = factory.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value;

        Assert.NotNull(options.FallbackPolicy);
        Assert.Contains(options.FallbackPolicy.Requirements, r => r is DenyAnonymousAuthorizationRequirement);
    }
}
