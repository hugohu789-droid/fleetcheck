using FleetCheck.Integration.Tests.Logs;
using Microsoft.AspNetCore.Http;
using Npgsql;

namespace FleetCheck.Integration.Tests.Auth;

/// <summary>
/// FR-A1, FR-A4 and FR-L2: an account disabled after sign-in read it, while the sign-in waits for the account row
/// (the old Super Admin's retirement holds it FOR UPDATE), gets no session: 401, no refresh token, and the security
/// log row's reason is InactiveAccount, not PasswordChangedDuringSignIn. A password changed meanwhile keeps its own
/// reason (SecurityLogSignInTests).
/// </summary>
public sealed class SignInDisabledMeanwhileTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _factory.Dispose();

    [Theory]
    [InlineData(true)] // platform_user, as the old Super Admin
    [InlineData(false)] // app_user: the same check, for the disables that user management will add
    public async Task AnAccountDisabledWhileTheSignInWaitsGetsNoSession(bool platformUser)
    {
        // A fresh account per case, so disabling it touches no other test's account.
        var account = platformUser
            ? await AuthTestData.AddDemoPlatformUserAsync(_factory)
            : await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Signing In", Application.Authorization.SystemRoles.OrgUser);
        var table = platformUser ? "platform_user" : "app_user";
        var userAgent = SecurityLogRows.NewUserAgent();

        await using var holder = new NpgsqlConnection(postgres.ConnectionString);
        await holder.OpenAsync();
        await using var transaction = await holder.BeginTransactionAsync();
        await using (var lockRow = new NpgsqlCommand($"SELECT id FROM {table} WHERE id = @id FOR UPDATE", holder, transaction))
        {
            lockRow.Parameters.AddWithValue("id", account.Id);
            await lockRow.ExecuteScalarAsync();
        }

        // Sign-in reads the account as active and checks the password, then waits for the row in IssueForSignInAsync.
        var signIn = Task.Run(() => SignInRequests.SignInAsync(_factory.Server, account.Email, AuthTestData.Password, userAgent));
        await TestDatabases.WaitForLockWaitsAsync(postgres.ConnectionString, "FOR SHARE");

        await using (var disable = new NpgsqlCommand($"UPDATE {table} SET status = 'Disabled' WHERE id = @id", holder, transaction))
        {
            disable.Parameters.AddWithValue("id", account.Id);
            Assert.Equal(1, await disable.ExecuteNonQueryAsync());
        }

        await transaction.CommitAsync();

        var (status, _) = await signIn;
        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        var tokens = platformUser ? "platform_refresh_token WHERE platform_user_id" : "refresh_token WHERE app_user_id";
        Assert.Equal(0L, await TestDatabases.CountAsync(postgres.ConnectionString, $"SELECT count(*) FROM {tokens} = @id", new NpgsqlParameter("id", account.Id)));
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("SignInRefused", "InactiveAccount", account.Id), (row.Event, row.Reason, row.UserId));
    }
}
