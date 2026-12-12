using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FleetCheck.Application.Users;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Integration.Tests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FleetCheck.Integration.Tests.Users;

/// <summary>
/// specs/users.md, FR-U1: disabling a user or resetting their password revokes all their refresh tokens in the same
/// transaction, "so no earlier session lives on", even when a rotation of one of their tokens commits at that moment.
/// The write locks the user row, which the rotation holds (FOR KEY SHARE), before it reads the tokens, so it waits for
/// the rotation to commit and then revokes the new token too. Without that lock, the write would skip the old token
/// (revoked by then) and never see the new one.
/// </summary>
public sealed class UserSessionRaceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private AuthTestData _data = null!; // Set in InitializeAsync, which xUnit runs before each test.

    public async Task InitializeAsync()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString);
        _data = await AuthTestData.CreateAsync(factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // The write starts at either moment of the rotation. Before its save, the rotation holds the user row but not yet the
    // organisation's, which its new token's foreign key needs: a write that held the organisation's row FOR UPDATE while
    // waiting for the user would deadlock with it. Before its commit, the new token is inserted but not yet visible.
    [Theory]
    [InlineData("disable", true)]
    [InlineData("disable", false)]
    [InlineData("reset-password", true)]
    [InlineData("reset-password", false)]
    public async Task ARotationThatRunsDuringTheWriteHasItsNewTokenRevokedToo(string write, bool beforeTheSave)
    {
        var hook = new RotationHook();
        IInterceptor interceptor = beforeTheSave ? new BeforeARotationSaves(hook) : new WhileARotationCommits(hook);
        await using var factory = new ApiFactory(postgres.ConnectionString, services =>
            services.ConfigureDbContext<FleetCheckDbContext>(options => options.AddInterceptors(interceptor)));
        using var client = factory.CreateClient(RefreshCookie.NoCookieJar);
        var adminToken = await AuthTestData.SignInAsync(client, _data.OrgAdminA);
        var phone = await RefreshCookie.SignInAsync(client, _data.OrgUserA);
        var rowVersion = await RowVersionAsync(client, adminToken, _data.OrgUserA.Id);
        Task<HttpStatusCode>? change = null;
        hook.Run = async () =>
        {
            // The write starts now, and must wait for the user row until the rotation commits.
            change = Task.Run(() => PostAsync(client, adminToken, $"/api/users/{_data.OrgUserA.Id}/{write}", rowVersion));
            await TestDatabases.WaitForLockWaitsAsync(postgres.ConnectionString, "FROM app_user WHERE id");
        };

        using var rotated = await RefreshCookie.RefreshAsync(client, phone.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var next = await RefreshCookie.SessionFromAsync(rotated);

        Assert.NotNull(change);
        Assert.Equal(HttpStatusCode.OK, await change);
        Assert.Equal(0, await ChangePasswordCalls.UnrevokedTokensAsync(postgres.ConnectionString, _data.OrgUserA));
        using var refresh = await RefreshCookie.RefreshAsync(client, next.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    private static async Task<uint> RowVersionAsync(HttpClient client, string token, Guid id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/api/users/{id}", UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UserResponse>())!.RowVersion;
    }

    private static async Task<HttpStatusCode> PostAsync(HttpClient client, string token, string path, uint rowVersion)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative))
        {
            Content = JsonContent.Create(new { rowVersion }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    // Runs `Run` once, at the rotation's moment an interceptor below watches for.
    private sealed class RotationHook
    {
        public Func<Task>? Run { get; set; }

        private bool _ran;

        public async Task RunOnceAsync()
        {
            if (Run is { } run && !_ran)
            {
                _ran = true;
                await run();
            }
        }
    }

    // A rotation's save starts: it holds the user row and has not yet sent its UPDATE and INSERT (as ChangePasswordTests).
    private sealed class BeforeARotationSaves(RotationHook hook) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var tokens = eventData.Context?.ChangeTracker.Entries<RefreshTokenBase>().ToList() ?? [];
            if (tokens.Any(e => e.State == EntityState.Added) && tokens.Any(e => e.State == EntityState.Modified))
            {
                await hook.RunOnceAsync();
            }

            return result;
        }
    }

    // A rotation commits: it has revoked its token and inserted the next one (as ChangePasswordTests).
    private sealed class WhileARotationCommits(RotationHook hook) : DbTransactionInterceptor
    {
        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            var tracker = eventData.Context?.ChangeTracker;
            var tokens = tracker?.Entries<RefreshTokenBase>().ToList() ?? [];
            if (tokens.Any(e => e.Entity.RevokedAt is not null) && tokens.Any(e => e.Entity.RevokedAt is null)
                && tracker?.Entries<IUserAccount>().Any() == false)
            {
                await hook.RunOnceAsync();
            }

            return result;
        }
    }
}
