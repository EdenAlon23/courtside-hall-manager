using Courtside.Api.Infrastructure;
using Courtside.Data;
using Courtside.Services;

var builder = WebApplication.CreateBuilder(args);

// Render (and most PaaS hosts) tell the app which port to bind through $PORT.
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services
    .AddCourtsideServices()
    .AddCourtsideAi(builder.Configuration)
    .AddCourtsideData(builder.Configuration.GetConnectionString("Default"))
    .AddCourtsideApi(builder.Configuration);

var app = builder.Build();

app.UseCourtsidePipeline();

await app.PrepareDatabaseAsync();

await app.RunAsync();

/// <summary>Exposed so WebApplicationFactory can boot the API in integration tests.</summary>
public partial class Program;
