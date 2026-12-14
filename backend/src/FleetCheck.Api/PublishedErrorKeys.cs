using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FleetCheck.Api;

/// <summary>
/// SPEC 7 and docs/backend.md, validation error keys: the one place that sets the key of every entry in a 400's
/// <c>errors</c>. Each source names a field its own way: the JSON reader as <c>$.displayName</c> (or <c>$</c> for the
/// body as a whole), FluentValidation as <c>DisplayName</c> or <c>Address.City</c>, query binding as <c>PageSize</c>,
/// and <see cref="Application.Common.FieldInvalidException"/> by its property name. All of them become the field's
/// path as the API description publishes it: camelCase segments joined by dots, array indexes kept
/// (<c>items[0].name</c>), no <c>$</c>. An error about the body as a whole has the empty key.
/// </summary>
internal static class PublishedErrorKeys
{
    public static string Of(string key)
    {
        if (key == "$")
        {
            return "";
        }

        if (key.StartsWith("$.", StringComparison.Ordinal))
        {
            key = key[2..];
        }

        // Each segment is a name, optionally followed by indexes: camelCase the name, keep the indexes.
        var segments = key.Split('.');
        for (var i = 0; i < segments.Length; i++)
        {
            var at = segments[i].IndexOf('[', StringComparison.Ordinal);
            var name = at < 0 ? segments[i] : segments[i][..at];
            segments[i] = JsonNamingPolicy.CamelCase.ConvertName(name) + (at < 0 ? "" : segments[i][at..]);
        }

        return string.Join('.', segments);
    }
}

/// <summary>
/// Wraps MVC's <see cref="ProblemDetailsFactory"/> so every validation problem it builds has published keys
/// (<see cref="PublishedErrorKeys"/>). Every 400 with field errors is built here: <c>[ApiController]</c>'s automatic
/// 400 (a body or query that does not bind), <see cref="ValidationFilter"/>, and
/// <see cref="ProblemExceptionHandler"/> for <see cref="Application.Common.FieldInvalidException"/>.
/// Registered in <c>Program.cs</c>; <c>ErrorKeyTests</c> fails if an endpoint answers a key that is not one of its published fields.
/// </summary>
internal sealed class PublishedErrorKeysProblemDetailsFactory(ProblemDetailsFactory inner) : ProblemDetailsFactory
{
    public override ProblemDetails CreateProblemDetails(
        HttpContext httpContext, int? statusCode = null, string? title = null, string? type = null, string? detail = null, string? instance = null) =>
        inner.CreateProblemDetails(httpContext, statusCode, title, type, detail, instance);

    public override ValidationProblemDetails CreateValidationProblemDetails(
        HttpContext httpContext, ModelStateDictionary modelStateDictionary, int? statusCode = null, string? title = null,
        string? type = null, string? detail = null, string? instance = null)
    {
        var problem = inner.CreateValidationProblemDetails(httpContext, modelStateDictionary, statusCode, title, type, detail, instance);

        // Two sources can name the same field differently (Email and $.email); their messages go under one key.
        var published = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var (key, messages) in problem.Errors)
        {
            var name = PublishedErrorKeys.Of(key);
            published[name] = published.TryGetValue(name, out var earlier) ? [.. earlier, .. messages] : messages;
        }

        problem.Errors.Clear();
        foreach (var (key, messages) in published)
        {
            problem.Errors[key] = messages;
        }

        return problem;
    }
}

internal static class PublishedErrorKeysSetup
{
    /// <summary>Replaces MVC's factory with the wrapped one. Call after <c>AddControllers</c>, which registers it.</summary>
    public static IServiceCollection AddPublishedErrorKeys(this IServiceCollection services)
    {
        var mvc = services.Single(d => d.ServiceType == typeof(ProblemDetailsFactory));
        services.Remove(mvc);
        services.AddSingleton<ProblemDetailsFactory>(provider => new PublishedErrorKeysProblemDetailsFactory(
            // AddControllers registers it by its type, not as an instance or a factory, so there is one.
            (ProblemDetailsFactory)ActivatorUtilities.CreateInstance(provider, mvc.ImplementationType!)));
        return services;
    }
}
