using System.Net;
using FleetCheck.Application.Authorization;
using FleetCheck.Application.Users;
using FleetCheck.Integration.Tests.Auth;

namespace FleetCheck.Integration.Tests.Users;

/// <summary>
/// SPEC FR-U1 and FR-U2, reading users: the Org Admin lists and reads the users of their own organisation, paged
/// (docs/backend.md, lists are paged), and no other role can. Each test has its own two organisations
/// (<see cref="AuthTestData"/>), and compares the answer with that organisation's users read at test time.
/// </summary>
public sealed class UserReadTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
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
    public async Task TheOrgAdminListsTheOrganisationsUsersWithRolesStatusAndDemoFlagInNameOrder()
    {
        // A demo account, two users with the same name (ordered by email), and the disabled user from AuthTestData.
        await AuthTestData.AddDemoAppUserAsync(_factory, _data.TenantA);
        await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Anna Same", SystemRoles.OrgUser);
        await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, "Anna Same", SystemRoles.OrgUser);
        var expected = await UserCalls.ExpectedAsync(_factory, _data.TenantA);
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await UserCalls.GetAsync(_client, token, "/api/users?page=1&pageSize=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await UserCalls.ReadPageAsync(response);
        Assert.Equal((expected.Count, 1, 100), (page.Total, page.Page, page.PageSize));
        Assert.Equal(expected.Select(Shape), page.Items.Select(Shape));
        Assert.Contains(page.Items, u => u.Status == "disabled" && u.Id == _data.DisabledA.Id);
        Assert.Contains(page.Items, u => u.IsShared);
        Assert.Equal([SystemRoles.OrgAdmin], page.Items.Single(u => u.Id == _data.OrgAdminA.Id).Roles.Select(r => r.Code));
    }

    [Fact]
    public async Task WithNoPagingParametersTheFirstPageOfTwentyIsReturned()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await UserCalls.GetAsync(_client, token, "/api/users");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await UserCalls.ReadPageAsync(response);
        Assert.Equal((1, 20), (page.Page, page.PageSize));
    }

    [Fact]
    public async Task PagesFollowOnWithoutOverlapAndAPagePastTheEndIsEmpty()
    {
        foreach (var name in new[] { "Beth", "Carl", "Dora" })
        {
            await AuthTestData.AddNamedAppUserAsync(_factory, _data.TenantA, name, SystemRoles.OrgUser);
        }

        var expected = await UserCalls.ExpectedAsync(_factory, _data.TenantA);
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        var pages = new List<UserResponse>();
        for (var number = 1; number <= 3; number++)
        {
            using var response = await UserCalls.GetAsync(_client, token, $"/api/users?page={number}&pageSize=2");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var page = await UserCalls.ReadPageAsync(response);
            Assert.Equal((expected.Count, number, 2), (page.Total, page.Page, page.PageSize));
            pages.AddRange(page.Items);
        }

        // Six users: three pages of two, in order, each user once.
        Assert.Equal(6, expected.Count);
        Assert.Equal(expected.Select(u => u.Id), pages.Select(u => u.Id));

        using var past = await UserCalls.GetAsync(_client, token, "/api/users?page=4&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, past.StatusCode);
        var empty = await UserCalls.ReadPageAsync(past);
        Assert.Empty(empty.Items);
        Assert.Equal((expected.Count, 4, 2), (empty.Total, empty.Page, empty.PageSize));
    }

    [Theory]
    [InlineData("page=0&pageSize=20", "page")]
    [InlineData("page=abc&pageSize=20", "page")] // Does not bind, so refused before the validator.
    [InlineData("page=99999999999&pageSize=20", "page")] // As above: more than an int.
    [InlineData("page=1&pageSize=0", "pageSize")]
    [InlineData("page=1&pageSize=101", "pageSize")]
    [InlineData("page=2147483647&pageSize=100", "page")] // (page - 1) * pageSize overflows the row count to skip.
    [InlineData("page=21474838&pageSize=100", "page")] // The first page whose skip, 2,147,483,700, is over int.MaxValue.
    public async Task PagingOutOfBoundsIsRefusedWithTheFieldNamed(string query, string field)
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await UserCalls.GetAsync(_client, token, $"/api/users?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await UserCalls.ReadJsonAsync(response)).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(e => e.Name));
    }

    [Fact]
    public async Task TheLargestPageWhoseSkipFitsIsAccepted()
    {
        // (21474837 - 1) * 100 = 2,147,483,600, which is at most int.MaxValue: an empty page, not a 400 or a 500.
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await UserCalls.GetAsync(_client, token, "/api/users?page=21474837&pageSize=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await UserCalls.ReadPageAsync(response)).Items);
    }

    [Fact]
    public async Task TheOrgAdminReadsOneUser()
    {
        var expected = (await UserCalls.ExpectedAsync(_factory, _data.TenantA)).Single(u => u.Id == _data.DisabledA.Id);
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await UserCalls.GetAsync(_client, token, $"/api/users/{_data.DisabledA.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Shape(expected), Shape(await UserCalls.ReadUserAsync(response)));
    }

    [Fact]
    public async Task AnUnknownIdIsNotFound()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);

        using var response = await UserCalls.GetAsync(_client, token, $"/api/users/{Guid.CreateVersion7()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("OrgUser")]
    [InlineData("SuperAdmin")]
    public async Task NoRoleButTheOrgAdminMayReadUsers(string who)
    {
        var account = who == "OrgUser" ? _data.OrgUserA : _data.SuperAdmin;
        var token = await AuthTestData.SignInAsync(_client, account);

        using var list = await UserCalls.GetAsync(_client, token, "/api/users");
        using var one = await UserCalls.GetAsync(_client, token, $"/api/users/{_data.OrgAdminA.Id}");

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (list.StatusCode, one.StatusCode));
    }

    [Fact]
    public async Task WithNoTokenBothAreUnauthorized()
    {
        using var list = await UserCalls.GetAsync(_client, token: null, "/api/users");
        using var one = await UserCalls.GetAsync(_client, token: null, $"/api/users/{_data.OrgAdminA.Id}");

        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), (list.StatusCode, one.StatusCode));
    }

    [Fact]
    public async Task NeitherAnswerHasAPasswordHashOrTenant()
    {
        var token = await AuthTestData.SignInAsync(_client, _data.OrgAdminA);
        using var list = await UserCalls.GetAsync(_client, token, "/api/users");
        using var one = await UserCalls.GetAsync(_client, token, $"/api/users/{_data.OrgAdminA.Id}");

        var items = (await UserCalls.ReadJsonAsync(list)).GetProperty("items").EnumerateArray().ToList();
        var user = await UserCalls.ReadJsonAsync(one);

        Assert.NotEmpty(items);
        Assert.All(items.Append(user), u =>
        {
            var names = u.EnumerateObject().Select(p => p.Name).ToList();
            Assert.Equal(["id", "email", "displayName", "phone", "jobTitle", "status", "roles", "isShared", "mustChangePassword", "lastSignedInAt", "disabledAt", "rowVersion"], names);
        });
    }

    private static (Guid, string, string, string, string, bool, uint) Shape(UserResponse u) =>
        (u.Id, u.Email, u.DisplayName, u.Status, string.Join(",", u.Roles), u.IsShared, u.RowVersion);
}
