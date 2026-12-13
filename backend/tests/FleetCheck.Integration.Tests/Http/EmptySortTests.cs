using System.Net;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Drivers;

namespace FleetCheck.Integration.Tests.Http;

/// <summary>
/// An empty <c>?sort=</c> is 400 on <c>sort</c>, never a 500 (docs/backend.md, Endpoints), on the lists named in the
/// test. <c>/api/users</c> is not one of them: there an empty sort means the default order.
/// </summary>
public sealed class EmptySortTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task AnEmptySortIs400OnSort()
    {
        await using var factory = new ApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient();
        var data = await AuthTestData.CreateAsync(factory, postgres.ConnectionString);
        var admin = new DriverCalls(client, await AuthTestData.SignInAsync(client, data.OrgAdminA));
        var superAdmin = new DriverCalls(client, await AuthTestData.SignInAsync(client, data.SuperAdmin));

        foreach (var (calls, path) in new[]
        {
            (admin, "/api/vehicles"), (admin, "/api/todos"), (admin, "/api/log-entries"), (admin, "/api/drivers"), (superAdmin, "/api/platform/organisations"),
        })
        {
            using var response = await calls.SendAsync(HttpMethod.Get, $"{path}?sort=");
            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{path}: {response.StatusCode}");
            await DriverCalls.AssertFieldErrorAsync(response, "sort");
        }
    }
}
