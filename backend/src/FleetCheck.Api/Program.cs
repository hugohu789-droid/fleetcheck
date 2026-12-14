using FleetCheck.Api;
using FleetCheck.Api.Auth;
using FleetCheck.Api.Demo;
using FleetCheck.Api.Jobs;
using FleetCheck.Application;
using FleetCheck.Application.Common;
using FleetCheck.Application.Demo;
using FleetCheck.Application.Health;
using FleetCheck.Application.Logs;
using FleetCheck.Infrastructure;
using FleetCheck.Infrastructure.Files;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ProblemExceptionHandler>();
// Request validation is FluentValidation only (docs/backend.md, Validation): the filter runs each
// argument's validator, and non-nullable reference properties are not implicitly [Required], so
// the validator is the one place a request's rules live.
builder.Services.AddControllers(options =>
{
    // Before every other MVC filter (an authorization filter runs before binding and validation): an account still
    // on its temporary password is refused, except on the endpoints that let it change it (FR-A1).
    options.Filters.Add<TemporaryPasswordFilter>();
    options.Filters.Add<ValidationFilter>();
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});
// Validation error keys (SPEC 7): MVC's problem details factory builds every 400 with field errors, so wrapping it
// is the one place that publishes each key as the field's camelCase path (PublishedErrorKeys).
builder.Services.AddPublishedErrorKeys();
builder.Services.AddApplication();

// Sign-in and access tokens (FR-A1, FR-A2): JWT bearer authentication with the API's own key.
builder.Services.AddAccessTokens();
// The sign-in rate limit (FR-A1): one set of counters for the whole API, applied on the login action.
// The counters are in memory: right for the one API replica the demo runs (infra/main.bicep); a restart
// resets them.
builder.Services.AddSingleton(p => new LoginRateLimiter(p.GetRequiredService<TimeProvider>()));
builder.Services.AddScoped<LoginRateLimitFilter>();
// The change-password rate limit (FR-A3), per account, in memory for the same reason.
builder.Services.AddSingleton(p => new ChangePasswordRateLimiter(p.GetRequiredService<TimeProvider>()));
builder.Services.AddScoped<ChangePasswordRateLimitFilter>();
builder.Services.AddSingleton<FilesEnabledFilter>();

// Every endpoint requires a signed-in user unless it is marked [AllowAnonymous] with a comment
// saying why (docs/backend.md). Permission policies on each endpoint come on top of this: one per
// permission code (SPEC 3.2).
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    options.AddPermissionPolicies();
});
builder.Services.AddOpenApi(options => options.AddOperationTransformer<CamelCaseQueryParameters>());
builder.Services.AddInfrastructure();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<ICurrentTenant, CurrentTenant>();
builder.Services.AddScoped<IRequestInfo, RequestInfo>();
builder.Services.AddSingleton<IAppVersion, AppVersion>();
builder.Services.AddScoped<GetHealth>();

// The client IP and scheme from X-Forwarded-* headers, only from our own proxy (ForwardedHeadersSetup).
builder.Services.AddForwardedHeadersFromOurProxy();

// Background jobs: deleting dead refresh tokens daily (FR-A2) and recalculating due items daily (FR-C5). Jobs:Enabled switches them off (tests).
builder.Services.AddOptions<JobOptions>().BindConfiguration(JobOptions.Section).ValidateOnStart();
builder.Services.AddHostedService<RefreshTokenCleanupJob>();
builder.Services.AddHostedService<ComplianceRecalculationJob>();

// Receipts and photos: off without a folder; a folder that cannot be written to stops the API (FilesOptions.Validator).
// Also off on a public demo whatever the folder: anyone can sign in there, so it takes no one's real photos
// (specs/demo-data.md, Limits of the public demo). Docker Compose runs as Development, where they stay on.
builder.Services.AddOptions<FilesOptions>().BindConfiguration(FilesOptions.Section)
    .PostConfigure<IOptions<DemoOptions>, IHostEnvironment>((files, demo, environment) =>
        files.Path = demo.Value.Enabled && !environment.IsDevelopment() ? null : files.Path)
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<FilesOptions>, FilesOptions.Validator>();

// FleetAdmin, the Super Admin (FR-A4), created at start-up from two secrets; registered before demo mode so it
// is created first. A half-set or bad secret stops the API (FleetAdminOptions.Validator).
builder.Services.AddOptions<FleetAdminOptions>().BindConfiguration(FleetAdminOptions.Section).ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<FleetAdminOptions>, FleetAdminOptions.Validator>();
builder.Services.AddHostedService<FleetAdminSetup>();

// The old public Super Admin is disabled once another active Super Admin exists (FR-A4); registered after FleetAdmin,
// so FleetAdmin is created first in the same start.
builder.Services.AddHostedService<DemoSuperAdminRetirementSetup>();

// Demo mode (FR-A4): the demo organisations and accounts are written at start-up, and the login page lists
// them. The use case takes the bound options object, so Application needs no options package.
builder.Services.AddOptions<DemoOptions>().BindConfiguration(DemoOptions.Section).ValidateOnStart();
builder.Services.AddSingleton(provider => provider.GetRequiredService<IOptions<DemoOptions>>().Value);
builder.Services.AddScoped<GetDemoAccounts>();
builder.Services.AddHostedService<DemoSeeding>();

var app = builder.Build();

// The ValidateOnStart checks above (a bad or half-set FleetAdmin secret, Jobs:Enabled, Demo, Jwt) run here, before
// app.Run(), so a bad setting throws before the host starts. The host's own start would run them too, but there a
// failure makes Run() dispose the host on this thread while WebApplicationFactory's deferred host, on the test's
// thread, may still be resolving services from it: the test then sometimes got ObjectDisposedException instead of
// the OptionsValidationException (FleetAdminTests). Thrown here, the host is never started or disposed, and the
// factory gets the real error from the entry point.
app.Services.GetRequiredService<IStartupValidator>().Validate();

// First, so everything after it (rate limit, logging, security log) sees the real client.
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
// Sign-in ignores any access token sent with it ([IgnoresAccessToken]).
app.UseIgnoresAccessToken();
app.UseAuthorization();
app.MapControllers();

// The OpenAPI document is the contract the front end's TypeScript types are generated from
// (backend/openapi.json). Served only in Development; it is not needed in production.
if (app.Environment.IsDevelopment())
{
    // Anonymous: the document describes the API's shape, not data, and is served in Development only.
    app.MapOpenApi().AllowAnonymous();
}

app.Run();

// Makes Program visible to WebApplicationFactory<Program> in Integration.Tests.
public partial class Program;
