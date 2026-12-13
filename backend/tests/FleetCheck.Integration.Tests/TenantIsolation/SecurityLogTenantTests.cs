using FleetCheck.Api.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Logs;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Logs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using static FleetCheck.Integration.Tests.Logs.SignInRequests;

namespace FleetCheck.Integration.Tests.TenantIsolation;

/// <summary>
/// SPEC 7.1 and FR-L2 for the security log at sign-in: a row lands only in the organisation of the account found,
/// whatever access token the caller sends along, and an organisation's scope sees only its own rows. The strongest
/// forgery is a signed-in user of organisation A sending A's own valid token with a sign-in for B's user.
/// </summary>
public sealed class SecurityLogTenantTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private TestServer _server = null!; // As above.
    private AuthTestData _data = null!; // As above.
    private string _tokenA = null!; // As above: OrgAdminA's access token.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _server = _factory.Server;
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
        using var client = _factory.CreateClient();
        _tokenA = await AuthTestData.SignInAsync(client, _data.OrgAdminA);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task WithAsTokenEveryRefusalGetsTheSame401AndItsRowLandsWhereItWouldWithoutIt()
    {
        // Without the token ignored, B's user's refusal would be 500 (a scope for B inside A's signed-in request), and
        // 500 against 401 would tell A's user which emails belong to another organisation's users (FR-A1).
        var attempts = new (string Email, string Table, Guid? TenantId, Guid? UserId)[]
        {
            (_data.OrgAdminB.Email, "security_log", _data.TenantB, _data.OrgAdminB.Id),
            ($"nobody-{Guid.CreateVersion7():N}@example.com", "platform_security_log", null, null),
            (_data.SuperAdmin.Email, "platform_security_log", null, _data.SuperAdmin.Id),
            (_data.OrgUserA.Email, "security_log", _data.TenantA, _data.OrgUserA.Id),
        };

        var bodies = new List<string>();
        foreach (var (email, table, tenantId, userId) in attempts)
        {
            var userAgent = SecurityLogRows.NewUserAgent();
            var (status, body) = await SignInAsync(_server, email, "Wrong-password-1", userAgent, accessToken: _tokenA);

            Assert.Equal(StatusCodes.Status401Unauthorized, status);
            bodies.Add(WithoutTraceId(body));
            var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
            Assert.Equal((table, tenantId, userId), (row.Table, row.TenantId, row.UserId));

            // Written with nobody signed in: the ignored token's user is not the row's author either.
            Assert.Null(row.CreatedBy);
        }

        Assert.All(bodies, b => Assert.Equal(bodies[0], b));
    }

    [Fact]
    public async Task WithAsTokenRefusalsByTheRequestChecksAndTheRateLimitAreInThePlatformLogWithNobody()
    {
        // No password: the validator refuses ten, and the eleventh is over the limit for the client and email.
        var userAgent = SecurityLogRows.NewUserAgent();
        var body = System.Text.Json.JsonSerializer.Serialize(new { email = _data.OrgAdminB.Email });
        var statuses = new List<int>();
        for (var i = 0; i <= LoginRateLimiter.PerIpAndEmail; i++)
        {
            statuses.Add((await SendAsync(_server, body, userAgent, accessToken: _tokenA)).Status);
        }

        Assert.Equal([.. Enumerable.Repeat(StatusCodes.Status400BadRequest, LoginRateLimiter.PerIpAndEmail), StatusCodes.Status429TooManyRequests], statuses);
        var rows = await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent);
        Assert.Equal([.. Enumerable.Repeat("InvalidRequest", LoginRateLimiter.PerIpAndEmail), "RateLimited"], rows.Select(r => r.Reason));
        Assert.All(rows, r => Assert.Equal(("platform_security_log", (Guid?)null, (Guid?)null, (Guid?)null), (r.Table, r.TenantId, r.UserId, r.CreatedBy)));
    }

    [Fact]
    public async Task WithAsTokenBsRightPasswordSignsInAsBsUserAndIsRecordedOnlyInBsLog()
    {
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, body) = await SignInAsync(_server, _data.OrgAdminB.Email, AuthTestData.Password, userAgent, accessToken: _tokenA);

        Assert.Equal(StatusCodes.Status200OK, status);
        var token = new JsonWebToken(System.Text.Json.JsonDocument.Parse(body).RootElement.GetProperty("accessToken").GetString());
        Assert.Equal(_data.OrgAdminB.Id.ToString(), token.Subject);
        Assert.Equal(_data.TenantB.ToString(), token.GetClaim(ClaimNames.TenantId).Value);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.TenantB, _data.OrgAdminB.Id, "SignInSucceeded"), (row.Table, row.TenantId, row.UserId, row.Event));
    }

    [Fact]
    public async Task WithAsTokenTheSuperAdminsRightPasswordSignsIn()
    {
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await SignInAsync(_server, _data.SuperAdmin.Email, AuthTestData.Password, userAgent, accessToken: _tokenA);

        Assert.Equal(StatusCodes.Status200OK, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("platform_security_log", _data.SuperAdmin.Id), (row.Table, row.UserId));
    }

    [Fact]
    public async Task AnOrganisationsScopeSeesOnlyItsOwnRows()
    {
        // Anyone can add a wrong-password row to B's log by trying B's user's email (SPEC FR-L2: the account is known);
        // it is still B's row, and A never sees it.
        await SignInAsync(_server, _data.OrgAdminB.Email, "Wrong-password-1", SecurityLogRows.NewUserAgent(), accessToken: _tokenA);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
        List<SecurityLogEntry> seenByA, seenByB;
        using (TenantScope.For(_data.TenantA))
        {
            seenByA = await db.Set<SecurityLogEntry>().AsNoTracking().ToListAsync();
        }

        using (TenantScope.For(_data.TenantB))
        {
            seenByB = await db.Set<SecurityLogEntry>().AsNoTracking().ToListAsync();
        }

        Assert.Contains(seenByA, e => e.AppUserId == _data.OrgAdminA.Id && e.Event == SecurityEventType.SignInSucceeded);
        Assert.All(seenByA, e => Assert.Equal(_data.TenantA, e.TenantId));
        Assert.DoesNotContain(seenByA, e => e.AppUserId == _data.OrgAdminB.Id);
        Assert.Contains(seenByB, e => e.AppUserId == _data.OrgAdminB.Id && e.Reason == SecurityEventReason.WrongPassword);
        Assert.All(seenByB, e => Assert.Equal(_data.TenantB, e.TenantId));
    }

    // The problem details' traceId differs per request.
    private static string WithoutTraceId(string body) =>
        System.Text.RegularExpressions.Regex.Replace(body, "\"traceId\":\"[^\"]*\"", "");
}
