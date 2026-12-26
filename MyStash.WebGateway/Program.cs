using MyStash.WebGateway.Components;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(); // Aspire defaults (service discovery, health checks, telemetry)

builder.Services.AddRazorComponents();
builder.Services.AddAntiforgery();

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver();

var app = builder.Build();

app.UseStaticFiles();  // Serves static CSS/JS/assets
app.UseAntiforgery();

app.MapRazorComponents<App>();

app.MapReverseProxy(); // Forwards /api/* to BFF with all Set-Cookie & X-Forwarded-* headers intact
app.MapDefaultEndpoints();

app.Run();
