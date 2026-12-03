using FleetCheck.Api;
using FleetCheck.Application.Health;
using FleetCheck.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddInfrastructure();
builder.Services.AddSingleton<IAppVersion, AppVersion>();
builder.Services.AddScoped<GetHealth>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapControllers();

// The OpenAPI document is the contract the front end's TypeScript types are generated from
// (backend/openapi.json). Served only in Development; it is not needed in production.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.Run();

// Makes Program visible to WebApplicationFactory<Program> in Integration.Tests.
public partial class Program;
