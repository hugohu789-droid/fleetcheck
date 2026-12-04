using System.Net;
using System.Net.Http.Json;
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

    [Fact]
    public async Task EachOrganisationsUserSeesOnlyTheirOwnOrganisationsName()
    {
        // Real sign-ins, one per organisation: the name comes from the token's organisation, never the other one.
        foreach (var (account, own, other) in new[]
        {
            (_data.OrgAdminA, _data.OrganisationAName, _data.OrganisationBName),
            (_data.OrgAdminB, _data.OrganisationBName, _data.OrganisationAName),
        })
        {
            var token = await AuthTestData.SignInAsync(_client, account);

            using var response = await AuthTestData.GetMeAsync(_client, token);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var me = await response.Content.ReadFromJsonAsync<SignedInUserResponse>();
            Assert.NotNull(me);
            Assert.Equal(own, me.OrganisationName);
            Assert.DoesNotContain(other, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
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

        Assert.DoesNotContain(_data.OrganisationAName, body, StringComparison.Ordinal);
        Assert.DoesNotContain(_data.OrganisationBName, body, StringComparison.Ordinal);
    }
}
