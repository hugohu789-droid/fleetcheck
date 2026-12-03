using System.Net;
using System.Security.Claims;
using System.Text;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// FR-A2: the API accepts only access tokens it could have issued itself: HS256, signed with its key, for
/// its issuer and audience, unexpired, with an expiry. Each token here differs from a valid one in one
/// way only; the first test shows the valid one is accepted, so each refusal is down to that one change.
/// </summary>
public sealed class AccessTokenTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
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
    public async Task AValidTokenBuiltByTheTestIsAccepted()
    {
        using var response = await AuthTestData.GetMeAsync(_client, Token());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AnExpiredTokenIsRefused()
    {
        // Two minutes past expiry: beyond the clock skew the API allows.
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var token = Token(d =>
        {
            d.IssuedAt = now.AddMinutes(-17);
            d.NotBefore = now.AddMinutes(-17);
            d.Expires = now.AddMinutes(-2);
        });

        await AssertRefusedAsync(token);
    }

    [Fact]
    public async Task ATokenWithoutAnExpiryIsRefused() =>
        await AssertRefusedAsync(Token(d => d.Expires = null));

    [Fact]
    public async Task ATokenSignedWithAnotherKeyIsRefused()
    {
        var otherKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("another-key-the-api-does-not-know-0123456789"));

        await AssertRefusedAsync(Token(d => d.SigningCredentials = new SigningCredentials(otherKey, SecurityAlgorithms.HmacSha256)));
    }

    [Fact]
    public async Task AnUnsignedTokenIsRefused() =>
        await AssertRefusedAsync(Token(d => d.SigningCredentials = null));

    [Fact]
    public async Task ATokenSignedWithTheRightKeyButAnotherAlgorithmIsRefused()
    {
        var key = new SymmetricSecurityKey(ApiFactory.TestSigningKeyBytes);

        await AssertRefusedAsync(Token(d => d.SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha512)));
    }

    [Fact]
    public async Task ATokenForAnotherIssuerIsRefused() =>
        await AssertRefusedAsync(Token(d => d.Issuer = "someone-else"));

    [Fact]
    public async Task ATokenForAnotherAudienceIsRefused() =>
        await AssertRefusedAsync(Token(d => d.Audience = "another-api"));

    [Fact]
    public async Task ATokenWhosePayloadWasChangedAfterSigningIsRefused()
    {
        // The signed token of A's Org Admin with its payload swapped for one naming B's Org Admin.
        var parts = Token().Split('.');
        var forgedPayload = new JsonWebToken(Token(d => d.Subject = Identity(_data.OrgAdminB.Id, _data.TenantB))).EncodedPayload;

        await AssertRefusedAsync($"{parts[0]}.{forgedPayload}.{parts[2]}");
    }

    [Fact]
    public async Task ARefusedTokenGetsAChallengeWithoutTheReason()
    {
        // IncludeErrorDetails = false: the reason (expired, bad signature, wrong issuer) would tell an
        // attacker which part of a forged token to fix next.
        var otherKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("another-key-the-api-does-not-know-0123456789"));
        using var response = await AuthTestData.GetMeAsync(_client, Token(d => d.SigningCredentials = new SigningCredentials(otherKey, SecurityAlgorithms.HmacSha256)));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var challenge = Assert.Single(response.Headers.WwwAuthenticate);
        Assert.Equal("Bearer", challenge.Scheme);
        Assert.Null(challenge.Parameter);
    }

    [Fact]
    public async Task ATokenFromSignInMeetsExactlyItsUsersPermissionPoliciesThroughTheBearerHandler()
    {
        // End to end: the token the API issues, read back by the JWT bearer handler as a real request would
        // be, meets the permission policies. A change to the claim names, MapInboundClaims or the
        // authentication type would make every policy refuse real users while hand-built principals pass.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgUserA);

        await using var scope = _factory.Services.CreateAsyncScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Request.Headers.Authorization = $"Bearer {token}";
        var authenticated = await http.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        Assert.True(authenticated.Succeeded);

        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        foreach (var code in Permissions.All.Select(p => p.Code))
        {
            var allowed = (await authorization.AuthorizeAsync(authenticated.Principal, code)).Succeeded;
            Assert.True(allowed == _data.OrgUserA.Permissions.Contains(code), $"{code}: allowed {allowed}");
        }
    }

    private async Task AssertRefusedAsync(string token)
    {
        using var response = await AuthTestData.GetMeAsync(_client, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // A valid token for A's Org Admin, as the API would issue it, changed by `change`.
    private string Token(Action<SecurityTokenDescriptor>? change = null)
    {
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = "fleetcheck",
            Audience = "fleetcheck-api",
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(15),
            Subject = Identity(_data.OrgAdminA.Id, _data.TenantA),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(ApiFactory.TestSigningKeyBytes), SecurityAlgorithms.HmacSha256),
        };
        change?.Invoke(descriptor);

        // Without this the handler adds an expiry of its own when none is set.
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
    }

    private static ClaimsIdentity Identity(Guid userId, Guid tenantId) =>
        new([new Claim(ClaimNames.Subject, userId.ToString()), new Claim(ClaimNames.TenantId, tenantId.ToString())]);
}
