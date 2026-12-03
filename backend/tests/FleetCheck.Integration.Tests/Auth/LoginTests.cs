using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FleetCheck.Application.Auth;
using FleetCheck.Application.Common;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// FR-A1 and FR-A2: <c>POST /api/auth/login</c> takes an email and password and returns a signed access
/// token that lasts 15 minutes and carries the user's organisation and permissions.
/// </summary>
public sealed class LoginTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private static readonly Uri _login = new("/api/auth/login", UriKind.Relative);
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
    public async Task AnOrgAdminGetsA15MinuteTokenForTheirOrganisationWithTheirPermissions()
    {
        using var response = await _client.PostAsJsonAsync(_login, new { email = _data.OrgAdminA.Email, password = AuthTestData.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AccessTokenResponse>();
        Assert.NotNull(body);
        Assert.Equal("Bearer", body.TokenType);

        var token = new JsonWebToken(body.AccessToken);
        Assert.Equal(SecurityAlgorithms.HmacSha256, token.Alg);
        Assert.Equal("fleetcheck", token.Issuer);
        Assert.Equal(["fleetcheck-api"], token.Audiences);
        Assert.Equal(_data.OrgAdminA.Id.ToString(), token.Subject);
        Assert.Equal(_data.TenantA.ToString(), token.GetClaim(ClaimNames.TenantId).Value);
        Assert.Equal(
            _data.OrgAdminA.Permissions.Order(StringComparer.Ordinal),
            token.Claims.Where(c => c.Type == ClaimNames.Permission).Select(c => c.Value).Order(StringComparer.Ordinal));

        // FR-A2: 15 minutes from issue, and the response says when.
        Assert.Equal(TimeSpan.FromMinutes(15), token.ValidTo - token.IssuedAt);
        Assert.Equal(token.ValidTo, body.ExpiresAt.UtcDateTime);

        // A token must not be kept by a browser or proxy cache.
        Assert.True(response.Headers.CacheControl?.NoStore, "Cache-Control: no-store");
    }

    [Fact]
    public async Task AnOrgUserGetsTheOrgUserPermissions()
    {
        var token = new JsonWebToken(await AuthTestData.SignInAsync(_client, _data.OrgUserA));

        Assert.Equal(_data.TenantA.ToString(), token.GetClaim(ClaimNames.TenantId).Value);
        Assert.Equal(
            _data.OrgUserA.Permissions.Order(StringComparer.Ordinal),
            token.Claims.Where(c => c.Type == ClaimNames.Permission).Select(c => c.Value).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ASuperAdminsTokenHasNoOrganisation()
    {
        var token = new JsonWebToken(await AuthTestData.SignInAsync(_client, _data.SuperAdmin));

        Assert.Equal(_data.SuperAdmin.Id.ToString(), token.Subject);
        Assert.False(token.TryGetClaim(ClaimNames.TenantId, out _), "A platform user's token must not carry a tenant");
        Assert.Equal(
            _data.SuperAdmin.Permissions.Order(StringComparer.Ordinal),
            token.Claims.Where(c => c.Type == ClaimNames.Permission).Select(c => c.Value).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task TheEmailMatchesWhateverItsCaseAndSurroundingSpaces()
    {
        using var response = await _client.PostAsJsonAsync(_login, new { email = $"  {_data.OrgAdminA.Email.ToUpperInvariant()} ", password = AuthTestData.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AWrongPasswordAnUnknownEmailAndADisabledAccountGetTheSame401()
    {
        // The disabled account is sent with its correct password: only its status is wrong.
        var attempts = new[]
        {
            new { email = _data.OrgAdminA.Email, password = "Wrong-password-1" },
            new { email = $"nobody-{Guid.CreateVersion7()}@example.com", password = AuthTestData.Password },
            new { email = _data.DisabledA.Email, password = AuthTestData.Password },
        };

        var bodies = new List<string>();
        foreach (var attempt in attempts)
        {
            using var response = await _client.PostAsJsonAsync(_login, attempt);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            bodies.Add(WithoutTraceId(await response.Content.ReadAsStringAsync()));
        }

        Assert.Contains(AuthenticationFailedException.SignInFailed, bodies[0], StringComparison.Ordinal);
        Assert.All(bodies, b => Assert.Equal(bodies[0], b));
    }

    [Fact]
    public async Task ADisabledSuperAdminCannotSignIn()
    {
        await AuthTestData.DisableAsync(postgres.ConnectionString, _data.SuperAdmin);

        using var response = await _client.PostAsJsonAsync(_login, new { email = _data.SuperAdmin.Email, password = AuthTestData.Password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AnEmailFoundInBothAnOrganisationAndThePlatformIsRefused()
    {
        // No index spans app_user and platform_user, and nothing creates users yet to stop this, so the
        // same email can be in both. Sign-in must refuse it rather than pick one: picking could hand an
        // organisation user's password a Super Admin token, or the reverse.
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            db.Add(new PlatformUser(_data.OrgAdminA.Email, "Same email", AuthTestData.Hash(AuthTestData.Password)));
            await db.SaveChangesAsync();
        }

        using var response = await _client.PostAsJsonAsync(_login, new { email = _data.OrgAdminA.Email, password = AuthTestData.Password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(AuthenticationFailedException.SignInFailed, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePasswordIsCheckedEvenWhenNoAccountMatchesOrTheAccountIsDisabled()
    {
        // The responses are the same (test above); this checks the work is the same too, so the response
        // time does not tell an unknown email or a disabled account from a wrong password.
        var verifier = new RecordingPasswordVerifier();
        await using var factory = new ApiFactory(postgres.ConnectionString, services => services.AddSingleton<IPasswordVerifier>(verifier));
        using var client = factory.CreateClient();

        using (await client.PostAsJsonAsync(_login, new { email = $"nobody-{Guid.CreateVersion7()}@example.com", password = AuthTestData.Password }))
        {
        }

        using (await client.PostAsJsonAsync(_login, new { email = _data.DisabledA.Email, password = AuthTestData.Password }))
        {
        }

        Assert.Equal(2, verifier.Hashes.Count);
        Assert.Null(verifier.Hashes[0]);
        Assert.NotNull(verifier.Hashes[1]);
    }

    [Fact]
    public void WithNoAccountThePasswordVerifierRefusesWhateverThePassword()
    {
        var verifier = _factory.Services.GetRequiredService<IPasswordVerifier>();

        Assert.False(verifier.Verify(null, AuthTestData.Password));
        Assert.False(verifier.Verify(null, ""));
    }

    [Fact]
    public async Task WithNoAccountTheRealVerifierStillChecksThePasswordAgainstAHash()
    {
        // The timing equaliser lives in PasswordVerifier itself: with no hash it must still run the hasher
        // once, against a hash, like a real check. A recording hasher shows the work is done.
        var hasher = new RecordingPasswordHasher();
        await using var factory = new ApiFactory(postgres.ConnectionString, services => services.AddSingleton<IPasswordHasher<object>>(hasher));
        var verifier = factory.Services.GetRequiredService<IPasswordVerifier>();

        Assert.False(verifier.Verify(null, AuthTestData.Password));

        var checkedAgainst = Assert.Single(hasher.VerifiedHashes);
        Assert.False(string.IsNullOrEmpty(checkedAgainst));
    }

    [Fact]
    public async Task AMissingEmailAndPasswordAre400ListingBothFields()
    {
        using var response = await _client.PostAsJsonAsync(_login, new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ValidationErrorsAsync(response);
        Assert.Contains("Email", errors);
        Assert.Contains("Password", errors);
    }

    [Fact]
    public async Task APasswordLongerThanTheLimitIs400()
    {
        var tooLong = new string('x', LoginRequest.PasswordMaxLength + 1);

        using var response = await _client.PostAsJsonAsync(_login, new { email = _data.OrgAdminA.Email, password = tooLong });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["Password"], await ValidationErrorsAsync(response));
    }

    private static async Task<List<string>> ValidationErrorsAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return [.. json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name)];
    }

    // Records each hash it is asked to check, and checks it like the real one.
    private sealed class RecordingPasswordHasher : IPasswordHasher<object>
    {
        private readonly PasswordHasher<object> _inner = new();

        public List<string> VerifiedHashes { get; } = [];

        public string HashPassword(object user, string password) => _inner.HashPassword(user, password);

        public PasswordVerificationResult VerifyHashedPassword(object user, string hashedPassword, string providedPassword)
        {
            VerifiedHashes.Add(hashedPassword);
            return _inner.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }

    private sealed class RecordingPasswordVerifier : IPasswordVerifier
    {
        private static readonly PasswordHasher<object> _hasher = new();

        public List<string?> Hashes { get; } = [];

        public bool Verify(string? passwordHash, string password)
        {
            Hashes.Add(passwordHash);
            return passwordHash is not null
                && _hasher.VerifyHashedPassword(new object(), passwordHash, password) != PasswordVerificationResult.Failed;
        }
    }

    // Problem details carry a per-request trace ID; everything else must match.
    private static string WithoutTraceId(string problemJson)
    {
        using var json = JsonDocument.Parse(problemJson);
        return JsonSerializer.Serialize(json.RootElement.EnumerateObject()
            .Where(p => p.Name != "traceId")
            .ToDictionary(p => p.Name, p => p.Value.ToString()));
    }
}
