using Microsoft.AspNetCore.Antiforgery;
using MyStash.WebGateway.Components;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(); // Aspire defaults (service discovery, health checks, telemetry)

builder.Services.AddRazorComponents();
builder.Services.AddAntiforgery();

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver();

var app = builder.Build();

app.Use(async (context, next) =>
{
    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
    logger.LogInformation(
        "Raw Headers -> Host: {Host} | X-Forwarded-Host: {XFHost} | X-Forwarded-For: {XFFor} | X-Forwarded-Proto: {XFProto}",
        context.Request.Host,
        context.Request.Headers["X-Forwarded-Host"].ToString(),
        context.Request.Headers["X-Forwarded-For"].ToString(),
        context.Request.Headers["X-Forwarded-Proto"].ToString());
    await next();
});

app.UseStaticFiles();  // Serves static CSS/JS/assets
app.UseAntiforgery();

app.MapRazorComponents<App>();

 // Forwards /api/* to BFF with all Set-Cookie & X-Forwarded-* headers intact
app.MapReverseProxy(proxyPipeline =>
{
    proxyPipeline.Use(async (context, next) =>
    {
        var path = context.Request.Path;
        var verb = context.Request.Method;

        if (verb == "POST" && !path.StartsWithSegments("/api/bff/callback") &&
            !path.StartsWithSegments("/api/bff/login") &&
            !path.StartsWithSegments("/api/bff/logout"))
        {
            // 1. Allow the request body stream to be read multiple times
            context.Request.EnableBuffering();

            // 2. Validate the anti-forgery token (this reads the form body)
            var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
            await antiforgery.ValidateRequestAsync(context);

            // 3. Rewind the stream so YARP can forward the full body to the BFF
            context.Request.Body.Position = 0;
        }

        await next();
    });
});

app.MapDefaultEndpoints();

app.Run();
