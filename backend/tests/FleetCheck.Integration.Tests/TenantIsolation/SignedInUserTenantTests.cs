using System.Net;
using FleetCheck.Application.Auth;
using FleetCheck.Integration.Tests.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 rules 1 and 7 for <c>GET /api/auth/me</c>: the user is looked up only in the organisation the
/// token names. The tokens here are the strongest forgery there is: signed with the real key, so they
/// pass validation, with the user ID of an account somewhere else. Only the lookup can refuse them.
/// </summary>
public sealed class SignedInUserTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private HttpClient _client = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _client = _factory.CreateClient();
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task ATokenForOrganisationANamingBsUserIsRefused()
    {
        using var response = await AuthTestData.GetMeAsync(_client, Token(_data.OrgAdminB.Id, _data.TenantA));

        await AssertRefusedWithoutDataAsync(response);
    }

    [Fact]
    public async Task ATokenForOrganisationBNamingAsUserIsRefused()
    {
        using var response = await AuthTestData.GetMeAsync(_client, Token(_data.OrgAdminA.Id, _data.TenantB));

        await AssertRefusedWithoutDataAsync(response);
    }

    [Fact]
    public async Task ATokenWithNoOrganisationNamingAnOrganisationUserIsRefused()
    {
        // Without a tenant the token reads as a platform user's; an organisation user is not one.
        using var response = await AuthTestData.GetMeAsync(_client, Token(_data.OrgAdminA.Id, tenantId: null));

        await AssertRefusedWithoutDataAsync(response);
    }

    [Fact]
    public async Task ATokenForAnOrganisationNamingThePlatformUserIsRefused()
    {
        using var response = await AuthTestData.GetMeAsync(_client, Token(_data.SuperAdmin.Id, _data.TenantA));

        await AssertRefusedWithoutDataAsync(response);
    }

    private string Token(Guid userId, Guid? tenantId) =>
        _factory.Services.GetRequiredService<IAccessTokenIssuer>().Issue(userId, tenantId, []).AccessToken;

    private async Task AssertRefusedWithoutDataAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        foreach (var account in new[] { _data.OrgAdminA, _data.OrgAdminB, _data.SuperAdmin })
        {
            Assert.DoesNotContain(account.Email, body, StringComparison.OrdinalIgnoreCase);
        }
    }
}
