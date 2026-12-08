using System.Data.Common;
using System.Net;
using FleetCheck.Application.Auth;
using FleetCheck.Domain.Users;
using FleetCheck.Infrastructure.Persistence;
using FleetCheck.Integration.Tests.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static FleetCheck.Integration.Tests.Logs.SignInRequests;

namespace FleetCheck.Integration.Tests.Logs;

/// <summary>
/// SPEC FR-L2, sign-in: every sign-in, succeeded or refused, writes one row with its reason, in the account's
/// organisation's <c>security_log</c> when an account is found and in <c>platform_security_log</c> otherwise, with
/// the real client IP and the user agent. No row holds the email or password sent.
/// </summary>
public sealed class SecurityLogSignInTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private TestServer _server = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        _factory = new ApiFactory(postgres.ConnectionString);
        _server = _factory.Server;
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task ASignInIsRecordedInTheOrganisationsLogWithTheClientAndUserAgent()
    {
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await SignInAsync(_server, _data.OrgAdminA.Email, AuthTestData.Password, userAgent);

        Assert.Equal(StatusCodes.Status200OK, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.TenantA, _data.OrgAdminA.Id), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("SignInSucceeded", (string?)null), (row.Event, row.Reason));
        Assert.Equal(IPAddress.Parse(Client), row.ClientIp);

        // SPEC 8: the audit columns, with nobody signed in when the row was written.
        Assert.Null(row.CreatedBy);
        Assert.Null(row.UpdatedBy);
        Assert.Equal(row.CreatedAt, row.UpdatedAt);
    }

    [Fact]
    public async Task TheSuperAdminsSignInIsRecordedInThePlatformLog()
    {
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await SignInAsync(_server, _data.SuperAdmin.Email, AuthTestData.Password, userAgent);

        Assert.Equal(StatusCodes.Status200OK, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("platform_security_log", (Guid?)null, _data.SuperAdmin.Id), (row.Table, row.TenantId, row.UserId));
        Assert.Equal("SignInSucceeded", row.Event);
    }

    [Fact]
    public async Task AnEmailWithNoAccountIsRecordedInThePlatformLogWithNoUser()
    {
        var row = await RefusedAsync($"nobody-{Guid.CreateVersion7():N}@example.com", AuthTestData.Password);

        Assert.Equal(("platform_security_log", (Guid?)null, (Guid?)null), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("SignInRefused", "NoAccount"), (row.Event, row.Reason));
    }

    [Fact]
    public async Task AnEmailInBothTablesIsRecordedInThePlatformLogWithNoUser()
    {
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FleetCheckDbContext>();
            db.Add(new PlatformUser(_data.OrgAdminA.Email, "Same email", AuthTestData.Hash(AuthTestData.Password)));
            await db.SaveChangesAsync();
        }

        var row = await RefusedAsync(_data.OrgAdminA.Email, AuthTestData.Password);

        Assert.Equal(("platform_security_log", (Guid?)null, (Guid?)null), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("SignInRefused", "AmbiguousEmail"), (row.Event, row.Reason));
    }

    [Fact]
    public async Task AWrongPasswordIsRecordedInTheAccountsOrganisationsLog()
    {
        var row = await RefusedAsync(_data.OrgAdminB.Email, "Wrong-password-1");

        Assert.Equal(("security_log", _data.TenantB, _data.OrgAdminB.Id), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("SignInRefused", "WrongPassword"), (row.Event, row.Reason));
    }

    [Fact]
    public async Task TheSuperAdminsWrongPasswordIsRecordedInThePlatformLogWithTheirId()
    {
        var row = await RefusedAsync(_data.SuperAdmin.Email, "Wrong-password-1");

        Assert.Equal(("platform_security_log", (Guid?)null, _data.SuperAdmin.Id), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("SignInRefused", "WrongPassword"), (row.Event, row.Reason));
    }

    [Fact]
    public async Task ADisabledAccountWithTheRightPasswordIsInactiveAndWithAWrongOneAWrongPassword()
    {
        // The password is checked before the status, so the log never records a wrong password as a disabled
        // account's right one.
        var right = await RefusedAsync(_data.DisabledA.Email, AuthTestData.Password);
        var wrong = await RefusedAsync(_data.DisabledA.Email, "Wrong-password-1");

        Assert.Equal(("security_log", _data.TenantA, _data.DisabledA.Id, "InactiveAccount"), (right.Table, right.TenantId, right.UserId, right.Reason));
        Assert.Equal(("security_log", _data.TenantA, _data.DisabledA.Id, "WrongPassword"), (wrong.Table, wrong.TenantId, wrong.UserId, wrong.Reason));
    }

    [Fact]
    public async Task APasswordChangedWhileSigningInIsRecordedAndNoSuccessIs()
    {
        // The real store, asked to issue for a hash that is no longer the stored one: what it sees when a password
        // change commits between the password check and the new session (FR-A3).
        await using var factory = new ApiFactory(postgres.ConnectionString, services =>
        {
            var real = services.Single(d => d.ServiceType == typeof(IRefreshTokens));
            services.Replace(ServiceDescriptor.Scoped<IRefreshTokens>(sp =>
                new ChangedBeforeIssue((IRefreshTokens)ActivatorUtilities.CreateInstance(sp, real.ImplementationType!)))); // Registered by type, so it has one.
        });
        var userAgent = SecurityLogRows.NewUserAgent();

        var (status, _) = await SignInAsync(factory.Server, _data.OrgUserA.Email, AuthTestData.Password, userAgent);

        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(("security_log", _data.TenantA, _data.OrgUserA.Id), (row.Table, row.TenantId, row.UserId));
        Assert.Equal(("SignInRefused", "PasswordChangedDuringSignIn"), (row.Event, row.Reason));
    }

    [Fact]
    public async Task EveryRefusalReasonDoesTheSameDatabaseWork()
    {
        // SPEC FR-L2, no new signal: the row must not make one refusal reason take longer than another. Each refusal
        // runs the same commands (the lookup, then one insert, in one save); only the table differs.
        var counter = new CommandCounter();
        await using var factory = new ApiFactory(postgres.ConnectionString, services =>
            services.ConfigureDbContext<FleetCheckDbContext>(options => options.AddInterceptors(counter)));
        var attempts = new (string Name, string Email, string Password)[]
        {
            ("no account", $"nobody-{Guid.CreateVersion7():N}@example.com", AuthTestData.Password),
            ("wrong password", _data.OrgAdminA.Email, "Wrong-password-1"),
            ("platform wrong password", _data.SuperAdmin.Email, "Wrong-password-1"),
            ("inactive", _data.DisabledA.Email, AuthTestData.Password),
        };

        // Started before counting: the start-up steps (DemoSuperAdminRetirement reads platform_user) are not a sign-in's work.
        _ = factory.Server;
        var work = new List<(string Name, int Commands, int Saves)>();
        foreach (var (name, email, password) in attempts)
        {
            counter.Reset();
            var (status, _) = await SignInAsync(factory.Server, email, password, SecurityLogRows.NewUserAgent());
            Assert.Equal(StatusCodes.Status401Unauthorized, status);
            work.Add((name, counter.Commands, counter.Saves));
        }

        Assert.All(work, w => Assert.Equal(1, w.Saves));
        Assert.All(work, w => Assert.Equal(work[0].Commands, w.Commands));
    }

    [Fact]
    public async Task NoRowHoldsTheEmailOrThePasswordSent()
    {
        var email = $"nobody-{Guid.CreateVersion7():N}@example.com";
        const string password = "Secret-sent-password-1";
        var userAgent = SecurityLogRows.NewUserAgent();
        await SignInAsync(_server, email, password, userAgent);
        await SignInAsync(_server, _data.OrgAdminA.Email, password, userAgent);

        var rows = await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent);

        Assert.Equal(2, rows.Count);
        var text = string.Join("|", rows.Select(r => r.ToString()));
        Assert.DoesNotContain(email, text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(_data.OrgAdminA.Email, text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(password, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThroughOurProxyTheForwardedClientIsStored()
    {
        var userAgent = SecurityLogRows.NewUserAgent();

        await SignInAsync(_server, _data.OrgAdminA.Email, "Wrong-password-1", userAgent, peer: OurProxy, forwardedFor: "198.51.100.23");

        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(IPAddress.Parse("198.51.100.23"), row.ClientIp);
    }

    [Theory]
    [InlineData("198.51.100.9", "198.51.100.9")]
    [InlineData("::ffff:198.51.100.9", "198.51.100.9")] // An IPv4 client as Kestrel may report it is stored as IPv4.
    [InlineData("2001:db8::5", "2001:db8::5")]
    public async Task FromAnyOtherAddressTheConnectionsAddressIsStoredNotTheHeaders(string peer, string stored)
    {
        var userAgent = SecurityLogRows.NewUserAgent();

        await SignInAsync(_server, _data.OrgAdminA.Email, "Wrong-password-1", userAgent, peer: IPAddress.Parse(peer), forwardedFor: "203.0.113.66");

        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(IPAddress.Parse(stored), row.ClientIp);
    }

    public static TheoryData<string, string?> HostileUserAgents => new()
    {
        { "Mozilla/5.0\0 (NUL)", "Mozilla/5.0 (NUL)" },
        { "tab\tand\r\nnew line\u007f\u0085", "tabandnew line" },
        { "lone \ud800 surrogate", "lone � surrogate" },
        { "\0\t\r\n", null },
        { new string('a', 600), new string('a', 512) },
        // 511 characters, then a pair of surrogates that would make 513: the pair is left out, not split.
        { new string('a', 511) + "\U0001F600" + "b", new string('a', 511) },
        { new string('a', 510) + "\U0001F600" + "b", new string('a', 510) + "\U0001F600" },
    };

    [Theory]
    [MemberData(nameof(HostileUserAgents))]
    public async Task AHostileUserAgentIsStoredCleanedAndTheRightPasswordStillSignsIn(string sent, string? stored)
    {
        // The success row is saved in the session's transaction, so a user agent that failed the INSERT would fail
        // a right-password sign-in, and (for a password change) tell the caller its guess was right.
        var (status, _) = await SignInAsync(_server, _data.OrgUserA.Email, AuthTestData.Password, sent);

        Assert.Equal(StatusCodes.Status200OK, status);
        var row = Assert.Single(await SecurityLogRows.OfUserAsync(postgres.ConnectionString, _data.OrgUserA.Id));
        Assert.Equal("SignInSucceeded", row.Event);
        Assert.Equal(stored, row.UserAgent);
    }

    [Fact]
    public async Task WithNoUserAgentHeaderNoneIsStored()
    {
        var (status, _) = await SignInAsync(_server, _data.OrgUserA.Email, AuthTestData.Password, userAgent: null);

        Assert.Equal(StatusCodes.Status200OK, status);
        var row = Assert.Single(await SecurityLogRows.OfUserAsync(postgres.ConnectionString, _data.OrgUserA.Id));
        Assert.Null(row.UserAgent);
    }

    // Signs in with a fresh user agent, expects 401, and returns the one row it wrote.
    private async Task<SecurityLogRow> RefusedAsync(string email, string password)
    {
        var userAgent = SecurityLogRows.NewUserAgent();
        var (status, body) = await SignInAsync(_server, email, password, userAgent);

        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        Assert.Contains(AuthenticationFailedException.SignInFailed, body, StringComparison.Ordinal);
        var row = Assert.Single(await SecurityLogRows.WithUserAgentAsync(postgres.ConnectionString, userAgent));
        Assert.Equal(IPAddress.Parse(Client), row.ClientIp);
        return row;
    }

    // The real store, except that every sign-in is issued against a hash that is not the stored one.
    private sealed class ChangedBeforeIssue(IRefreshTokens inner) : IRefreshTokens
    {
        public Task<SignInIssue> IssueForSignInAsync(Guid userId, Guid? tenantId, string verifiedPasswordHash, CancellationToken cancellationToken) =>
            inner.IssueForSignInAsync(userId, tenantId, AuthTestData.Hash("Changed-meanwhile-1"), cancellationToken);

        public Task<RefreshTokenMatch?> FindAsync(string value, CancellationToken cancellationToken) => inner.FindAsync(value, cancellationToken);

        public Task<RotationResult> RotateAsync(RefreshTokenMatch token, CancellationToken cancellationToken) => inner.RotateAsync(token, cancellationToken);

        public Task RevokeFamilyAsync(RefreshTokenMatch token, CancellationToken cancellationToken) => inner.RevokeFamilyAsync(token, cancellationToken);

        public Task RevokeAllAsync(Guid userId, Guid? tenantId, CancellationToken cancellationToken) => inner.RevokeAllAsync(userId, tenantId, cancellationToken);

        public Task RevokeOwnAsync(string value, Guid userId, Guid? tenantId, CancellationToken cancellationToken) => inner.RevokeOwnAsync(value, userId, tenantId, cancellationToken);
    }

    // Counts the database commands run and the saves made, across every context of the API.
    private sealed class CommandCounter : DbCommandInterceptor, ISaveChangesInterceptor
    {
        private int _commands;
        private int _saves;

        public int Commands => _commands;

        public int Saves => _saves;

        public void Reset() => (_commands, _saves) = (0, 0);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _commands);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _commands);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _commands);
            return ValueTask.FromResult(result);
        }

        public ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _saves);
            return ValueTask.FromResult(result);
        }
    }
}
