using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Rewrite;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(); // Aspire defaults (service discovery, health checks, telemetry)

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                             | ForwardedHeaders.XForwardedProto
                             | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver();

var app = builder.Build();

app.UseForwardedHeaders(); // Must run before MapReverseProxy()

// Rewrite clean URLs like /transactions -> /transactions.html if the file exists in wwwroot
var rewriteOptions = new RewriteOptions()
    .Add(context =>
    {
        var path = context.HttpContext.Request.Path.Value;
        if (string.IsNullOrEmpty(path) || path == "/" || path.StartsWith("/api", StringComparison.OrdinalIgnoreCase))
            return;

        // Only rewrite paths without a file extension
        if (!Path.HasExtension(path))
        {
            var htmlFile = Path.Combine(app.Environment.WebRootPath, path.TrimStart('/') + ".html");
            if (File.Exists(htmlFile))
            {
                context.HttpContext.Request.Path = path + ".html";
            }
        }
    });
app.UseRewriter(rewriteOptions);    

app.UseDefaultFiles(); // Serves wwwroot/index.html at "/"
app.UseStaticFiles();  // Serves static CSS/JS/assets

app.MapReverseProxy(); // Forwards /api/* to BFF with all Set-Cookie & X-Forwarded-* headers intact
app.MapDefaultEndpoints();

app.Run();
