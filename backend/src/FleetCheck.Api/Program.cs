using FleetCheck.Api;
using FleetCheck.Application.Health;
using FleetCheck.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddControllers();
builder.Services.AddInfrastructure();
builder.Services.AddSingleton<IAppVersion, AppVersion>();
builder.Services.AddScoped<GetHealth>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapControllers();

app.Run();

// Makes Program visible to WebApplicationFactory<Program> in Integration.Tests.
public partial class Program;
