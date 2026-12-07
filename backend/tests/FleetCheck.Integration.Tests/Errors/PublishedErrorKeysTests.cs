using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;

namespace FleetCheck.Integration.Tests.Errors;

/// <summary>
/// SPEC 7, validation error keys: the API's own problem details factory publishes every key as the field's camelCase
/// path. <c>ErrorKeyTests</c> covers every endpoint; no request type has nested fields or arrays yet, so these
/// cases are checked here, on the factory the API registers, as each source names them.
/// </summary>
public class PublishedErrorKeysTests
{
    [Theory]
    [InlineData("$", "")] // The JSON reader, about the body as a whole.
    [InlineData("", "")] // A validator rule on the whole request.
    [InlineData("$.displayName", "displayName")] // The JSON reader.
    [InlineData("DisplayName", "displayName")] // FluentValidation.
    [InlineData("PageSize", "pageSize")] // Query binding of a property.
    [InlineData("$.address.city", "address.city")]
    [InlineData("Address.City", "address.city")]
    [InlineData("$.items[0].name", "items[0].name")]
    [InlineData("Items[0].Name", "items[0].name")]
    [InlineData("Items[2][1]", "items[2][1]")]
    public async Task EachSourcesKeyIsPublishedAsTheCamelCasePath(string key, string published)
    {
        var errors = new ModelStateDictionary();
        errors.AddModelError(key, "Wrong.");

        var problem = await CreateAsync(errors);

        Assert.Equal([published], problem.Keys);
        Assert.Equal(["Wrong."], problem[published]);
    }

    [Fact]
    public async Task TwoNamesForOneFieldKeepBothMessagesUnderOneKey()
    {
        var errors = new ModelStateDictionary();
        errors.AddModelError("$.email", "Not a string.");
        errors.AddModelError("Email", "Required.");

        var problem = await CreateAsync(errors);

        Assert.Equal(["email"], problem.Keys);
        Assert.Equal(["Not a string.", "Required."], problem["email"].Order(StringComparer.Ordinal));
    }

    private static async Task<IDictionary<string, string[]>> CreateAsync(ModelStateDictionary errors)
    {
        await using var factory = new ApiFactory("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none");
        await using var scope = factory.Services.CreateAsyncScope();
        var problems = scope.ServiceProvider.GetRequiredService<ProblemDetailsFactory>();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        return problems.CreateValidationProblemDetails(context, errors).Errors;
    }
}
