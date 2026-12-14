using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using FleetCheck.Integration.Tests.Auth;
using FleetCheck.Integration.Tests.Files;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace FleetCheck.Integration.Tests.OpenApi;

/// <summary>
/// SPEC 7 and docs/backend.md, validation error keys: every key of a 400's <c>errors</c> is the field's path as the
/// API description publishes it, in camelCase (<c>displayName</c>, <c>address.city</c>, <c>items[0].name</c>), the
/// same whether the validator or the JSON reader refused it, and never starts with <c>$</c>. It is one of the fields the
/// description publishes for that operation, or an object that holds one (<c>address</c>). An error about the
/// body as a whole, with no field, has the empty key. The test sends bad requests to every operation in the API
/// description, so an endpoint added later is covered without changing it.
/// </summary>
public sealed partial class ErrorKeyTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime, IDisposable
{
    // These must be among the keys the test sees, so a walker that misses fields cannot pass with fewer.
    private static readonly string[] _mustSee = ["email", "password", "currentPassword", "newPassword", "displayName", "rowVersion", "page", "pageSize"];

    private readonly FileTestData _files = new(); // Files on: the file endpoints answer 404 without it.

    private ApiFactory _factory = null!; // Set in InitializeAsync, which xUnit runs before each test.
    private TestServer _server = null!; // As above.
    private AuthTestData _data = null!; // As above.

    public async Task InitializeAsync()
    {
        // Its own factory, so its own rate limiters: no other test's attempts count here.
        _factory = new ApiFactory(postgres.ConnectionString, settings: _files.Settings);
        _server = _factory.Server;
        _data = await AuthTestData.CreateAsync(_factory, postgres.ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose()
    {
        _factory.Dispose();
        _files.Dispose();
    }

    [Fact]
    public async Task EveryErrorKeyIsTheFieldsPublishedCamelCasePath()
    {
        var operations = await ApiOperations.ReadAsync();
        var caller = await CallerAsync();
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        var problems = new List<string>();

        foreach (var operation in operations)
        {
            var published = Published(operation);
            var refusedAField = false;
            foreach (var (query, body) in BadRequests(operation))
            {
                var (status, response) = await caller.SendAsync(operation, query, body);
                var request = $"{operation}{query} {body}";
                if (status >= 500)
                {
                    problems.Add($"{request}: {status}");
                    continue;
                }

                if (status != StatusCodes.Status400BadRequest)
                {
                    continue;
                }

                using var json = JsonDocument.Parse(response);
                if (!json.RootElement.TryGetProperty("errors", out var errors))
                {
                    continue;
                }

                foreach (var key in errors.EnumerateObject().Select(e => e.Name))
                {
                    keys.Add(key);
                    refusedAField |= key.Length > 0;
                    if (!PublishedPath().IsMatch(key) || (key.Length > 0 && !published.Contains(Index().Replace(key, "[0]"))))
                    {
                        problems.Add($"{request}: key \"{key}\"");
                    }
                }
            }

            // Otherwise its keys were never looked at: refused earlier (403, 404), or its fields take anything.
            if (published.Count > 0 && !refusedAField)
            {
                problems.Add($"{operation}: no bad request was answered with 400 and a field");
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
        Assert.Empty(_mustSee.Except(keys));
    }

    // The operation's fields, and the objects and lists that hold them: "address.city" gives "address" too.
    private static HashSet<string> Published(ApiOperation operation)
    {
        var published = new HashSet<string>(operation.QueryParameters, StringComparer.Ordinal);
        foreach (var field in operation.BodyFields)
        {
            for (var path = field; path.Length > 0; path = path[..Math.Max(path.LastIndexOf('.'), 0)])
            {
                published.Add(path);
                if (path.EndsWith("[0]", StringComparison.Ordinal))
                {
                    published.Add(path[..^3]);
                }
            }
        }

        return published;
    }

    [GeneratedRegex(@"\[\d+\]")]
    private static partial Regex Index();

    // Bad bodies and bad values, enough for each field to be refused by the JSON reader and by its validator.
    private static IEnumerable<(string Query, string? Body)> BadRequests(ApiOperation operation)
    {
        if (operation.HasJsonBody)
        {
            foreach (var raw in new[] { "", "{", "[]", "{}" })
            {
                yield return ("", raw);
            }

            foreach (var field in operation.BodyFields)
            {
                yield return ("", ApiOperations.BodyWith(field, new JsonObject())); // The wrong JSON type.
                yield return ("", ApiOperations.BodyWith(field, null));
            }
        }

        foreach (var parameter in operation.QueryParameters)
        {
            yield return ($"?{parameter}=abc", operation.HasJsonBody ? "{}" : null);
            yield return ($"?{parameter}=0", operation.HasJsonBody ? "{}" : null);
        }
    }

    // A camelCase name, optionally with [n] indexes, joined by dots; or empty for the body as a whole.
    [GeneratedRegex(@"^(|[a-z][A-Za-z0-9]*(\[\d+\])*(\.[a-z][A-Za-z0-9]*(\[\d+\])*)*)$")]
    private static partial Regex PublishedPath();

    private async Task<Caller> CallerAsync()
    {
        using var client = _factory.CreateClient();
        // Change password allows 5 attempts a minute per account, so its requests take turns among the accounts.
        var accounts = new[] { _data.OrgAdminA, _data.OrgUserA, _data.OrgAdminB, _data.SuperAdmin, _data.OtherSuperAdmin };
        var tokens = new List<string>();
        foreach (var account in accounts)
        {
            tokens.Add(await AuthTestData.SignInAsync(client, account));
        }

        return new Caller(_server, tokens, superAdmin: tokens[3], _data.OrgUserA.Id);
    }

    /// <summary>
    /// Sends a request to an operation as an account allowed to call it: the Org Admin by default, the Super Admin for
    /// the platform's, the accounts in turn for change password, and a new client address for each sign-in (the sign-in limit is per address).
    /// </summary>
    private sealed partial class Caller(TestServer server, IReadOnlyList<string> tokens, string superAdmin, Guid userId)
    {
        private int _turn;
        private int _address;

        public async Task<(int Status, string Body)> SendAsync(ApiOperation operation, string query, string? body)
        {
            var path = RouteParameter().Replace(operation.Path, userId.ToString()) + query;
            var token = operation.Path switch
            {
                "/api/auth/login" => null,
                "/api/auth/change-password" => tokens[_turn++ % tokens.Count],
                _ when operation.Path.StartsWith("/api/platform/", StringComparison.Ordinal) => superAdmin,
                _ => tokens[0],
            };
            var peer = IPAddress.Parse($"198.51.{100 + (_address / 250)}.{1 + (_address++ % 250)}");
            var context = await server.SendAsync(c =>
            {
                c.Connection.RemoteIpAddress = peer;
                c.Request.Method = operation.Method;
                c.Request.Scheme = "http";
                var at = path.IndexOf('?', StringComparison.Ordinal);
                c.Request.Path = at < 0 ? path : path[..at];
                c.Request.QueryString = at < 0 ? QueryString.Empty : new QueryString(path[at..]);
                if (token is not null)
                {
                    c.Request.Headers.Authorization = $"Bearer {token}";
                }

                if (body is not null)
                {
                    c.Request.ContentType = "application/json";
                    c.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
                }
            });
            using var reader = new StreamReader(context.Response.Body);
            return (context.Response.StatusCode, await reader.ReadToEndAsync());
        }

        [GeneratedRegex(@"\{[^}]+\}")]
        private static partial Regex RouteParameter();
    }
}
