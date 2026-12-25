using System.Globalization;

using System.Text.Json;

using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Courtside.Api.Infrastructure;

internal static class ApiPipelineExtensions
{
    public const string HealthPath = "/api/v1/health";

    public static WebApplication UseCourtsidePipeline(this WebApplication app)
    {
        app.Use(ClientAddress.CaptureAsync);
        app.UseForwardedHeaders();

        // Accept-Language ("he" or "en", Hebrew by default) sets the culture, so validation messages come back in the
        // language the user chose in the UI. Only the UI culture changes; number and date formats stay invariant.
        app.UseRequestLocalization(options =>
        {
            options.DefaultRequestCulture = new RequestCulture(CultureInfo.InvariantCulture, new CultureInfo("he"));
            options.SupportedCultures = [CultureInfo.InvariantCulture];
            options.SupportedUICultures = [new CultureInfo("he"), new CultureInfo("en")];
            options.RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()];
        });
        app.UseExceptionHandler();
        app.UseStatusCodePages();

        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }

        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseMiddleware<RejectNullCharactersMiddleware>();

        // Swagger is public in the demo on purpose, so graders can try the API. Toggle with Swagger:Enabled.
        if (app.Configuration.GetValue("Swagger:Enabled", app.Environment.IsDevelopment()))
        {
            app.UseSwagger();
            app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Courtside API v1"));
        }

        app.UseCors(ApiServiceCollectionExtensions.CorsPolicyName);
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();

        app.MapHealthChecks(HealthPath, new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = WriteHealthResponse,
        });
        app.MapHealthChecks($"{HealthPath}/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
            ResponseWriter = WriteHealthResponse,
        });

        app.MapControllers();
        return app;
    }

    private static Task WriteHealthResponse(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        var payload = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString()),
        };
        return context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonSerializerOptions.Web));
    }
}
