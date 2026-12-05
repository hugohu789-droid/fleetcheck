using System.Net;
using FleetCheck.Application.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// The access token signing key (Jwt:SigningKey, from the JWT_SIGNING_KEY secret in production). Outside
/// Development the API does not start without a usable key, rather than failing at the first sign-in.
/// In Development with no key it makes a random one for the life of the process, so no key needs to be
/// written in any file.
/// </summary>
public class SigningKeyTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    // Start-up validation runs before any database access.
    private const string _noDatabase = "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none";

    public static TheoryData<string?> UnusableKeys => new()
    {
        null,
        "",
        "not base64 at all!",
        // 31 different bytes: one short of the 256 bits HS256 needs.
        Convert.ToBase64String([.. Enumerable.Range(1, 31).Select(i => (byte)i)]),
        // Long enough, but one byte repeated: a placeholder, not a secret.
        Convert.ToBase64String(new byte[32]),
        Convert.ToBase64String(Enumerable.Repeat((byte)0xFF, 48).ToArray()),
    };

    [Theory]
    [MemberData(nameof(UnusableKeys))]
    public void OutsideDevelopmentTheApiDoesNotStartWithoutAUsableKey(string? key)
    {
        using var factory = new ApiFactory(_noDatabase, signingKey: key, environment: "Production");

        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient()).ToString();
        // The whole exception in the failure message: Assert.Contains would cut it to a few dozen characters.
        Assert.True(error.Contains("Jwt:SigningKey", StringComparison.Ordinal), error);
    }

    [Fact]
    public void OutsideDevelopmentAUsableKeyStartsTheApi()
    {
        using var factory = new ApiFactory(_noDatabase, environment: "Production");

        using var client = factory.CreateClient();
    }

    [Fact]
    public async Task InDevelopmentWithoutAKeyTheApiIssuesAndAcceptsItsOwnTokens()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString, signingKey: null, environment: "Development");
        using var client = factory.CreateClient();
        var data = await AuthTestData.CreateAsync(factory, postgres.ConnectionString);

        var token = await AuthTestData.SignInAsync(client, data.OrgAdminA);
        using var response = await AuthTestData.GetMeAsync(client, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task InDevelopmentWithoutAKeyATokenSignedWithTheTestKeyIsRefused()
    {
        // The random key really is used: a token signed with any other key, here the tests' one, fails.
        await using var withTestKey = new ApiFactory(postgres.ConnectionString);
        var data = await AuthTestData.CreateAsync(withTestKey, postgres.ConnectionString);
        var token = withTestKey.Services.GetRequiredService<IAccessTokenIssuer>().Issue(data.OrgAdminA.Id, data.TenantA, []).AccessToken;

        await using var withoutKey = new ApiFactory(postgres.ConnectionString, signingKey: null, environment: "Development");
        using var client = withoutKey.CreateClient();
        using var response = await AuthTestData.GetMeAsync(client, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
