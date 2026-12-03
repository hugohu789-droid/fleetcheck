using FleetCheck.Infrastructure.Persistence;
using Npgsql;

namespace FleetCheck.Integration.Tests.Persistence;

public class PostgresConnectionStringTests
{
    // The shape of the URL Neon gives out (console "Connection string", libpq URI format:
    // https://www.postgresql.org/docs/17/libpq-connect.html#LIBPQ-CONNSTRING-URIS, checked 2026-12-03).
    private const string _neonUrl =
        "postgresql://neondb_owner:s3cr%40t%2Fpw@ep-quiet-lake-a1b2c3d4-pooler.ap-southeast-2.aws.neon.tech/neondb"
        + "?sslmode=require&channel_binding=require";

    [Fact]
    public void ConvertsNeonUrlToNpgsqlKeywords()
    {
        var result = new NpgsqlConnectionStringBuilder(PostgresConnectionString.ToNpgsql(_neonUrl));

        Assert.Equal("ep-quiet-lake-a1b2c3d4-pooler.ap-southeast-2.aws.neon.tech", result.Host);
        Assert.Equal(5432, result.Port);
        Assert.Equal("neondb", result.Database);
        Assert.Equal("neondb_owner", result.Username);
        Assert.Equal(SslMode.Require, result.SslMode);
        Assert.Equal(ChannelBinding.Require, result.ChannelBinding);
    }

    [Fact]
    public void DecodesPercentEncodedPassword()
    {
        var result = new NpgsqlConnectionStringBuilder(PostgresConnectionString.ToNpgsql(_neonUrl));

        Assert.Equal("s3cr@t/pw", result.Password);
    }

    [Theory]
    [InlineData("postgres://u:p@db.example.test:6543/app", 6543)]
    [InlineData("POSTGRESQL://u:p@db.example.test/app", 5432)]
    public void AcceptsBothSchemesAndAnExplicitPort(string url, int expectedPort)
    {
        var result = new NpgsqlConnectionStringBuilder(PostgresConnectionString.ToNpgsql(url));

        Assert.Equal("db.example.test", result.Host);
        Assert.Equal(expectedPort, result.Port);
        Assert.Equal("app", result.Database);
    }

    [Theory]
    [InlineData("disable", SslMode.Disable)]
    [InlineData("prefer", SslMode.Prefer)]
    [InlineData("require", SslMode.Require)]
    [InlineData("verify-ca", SslMode.VerifyCA)]
    [InlineData("verify-full", SslMode.VerifyFull)]
    public void MapsEverySslMode(string sslMode, SslMode expected)
    {
        var result = new NpgsqlConnectionStringBuilder(
            PostgresConnectionString.ToNpgsql($"postgresql://u:p@db.example.test/app?sslmode={sslMode}"));

        Assert.Equal(expected, result.SslMode);
    }

    [Fact]
    public void LeavesNpgsqlKeywordFormatUnchanged()
    {
        const string keywords = "Host=postgres;Port=5432;Database=fleetcheck;Username=fleetcheck;Password=x";

        Assert.Equal(keywords, PostgresConnectionString.ToNpgsql(keywords));
    }

    [Fact]
    public void RejectsUnknownUrlParameterWithoutEchoingTheSecret()
    {
        // Dropping a parameter silently could turn off TLS or another safety setting, so it fails instead.
        var ex = Assert.Throws<FormatException>(() =>
            PostgresConnectionString.ToNpgsql("postgresql://u:topsecret@db.example.test/app?options=-c%20x"));

        Assert.Contains("options", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("topsecret", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("db.example.test", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsUnknownSslModeValue()
    {
        Assert.Throws<FormatException>(() =>
            PostgresConnectionString.ToNpgsql("postgresql://u:p@db.example.test/app?sslmode=sometimes"));
    }

    [Fact]
    public void RejectsMissingConnectionString()
    {
        Assert.Throws<InvalidOperationException>(() => PostgresConnectionString.ToNpgsql(null));
        Assert.Throws<InvalidOperationException>(() => PostgresConnectionString.ToNpgsql(" "));
    }
}
