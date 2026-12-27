using Aspire.Hosting.Pipelines;
using Azure;
using Azure.Identity;
using Azure.ResourceManager;
using Azure.ResourceManager.ContainerRegistry;
using Microsoft.Extensions.Logging;

var builder = DistributedApplication.CreateBuilder(args);

var acaEnv = builder.AddAzureContainerAppEnvironment("my-stash");

acaEnv.WithPipelineStepFactory(factoryContext =>
{
    var step = new PipelineStep
    {
        Name = $"delete-{acaEnv.Resource.Name}-acr",
        Description = "Deletes the ACR created for the Container Apps environment after deploy.",
        Action = async stepContext =>
        {
            var acrName = acaEnv.Resource.ContainerRegistry?.Outputs.TryGetValue("name", out var explicitName) == true
                ? explicitName?.ToString()
                : acaEnv.Resource.Outputs.TryGetValue("AZURE_CONTAINER_REGISTRY_NAME", out var defaultName)
                    ? defaultName?.ToString()
                    : null;

            if (string.IsNullOrWhiteSpace(acrName))
            {
                stepContext.Logger.LogWarning("Could not resolve ACR name from {EnvName}.", acaEnv.Resource.Name);
                return;
            }

            var armClient = new ArmClient(new DefaultAzureCredential());
            var subscription = await armClient.GetDefaultSubscriptionAsync(stepContext.CancellationToken);

            await foreach (var registry in subscription.GetContainerRegistriesAsync(stepContext.CancellationToken))
            {
                if (string.Equals(registry.Data.Name, acrName, StringComparison.OrdinalIgnoreCase))
                {
                    stepContext.Logger.LogInformation("Deleting ACR {AcrName}...", acrName);
                    await registry.DeleteAsync(WaitUntil.Completed, stepContext.CancellationToken);
                    break;
                }
            }
        }
    };

    step.RequiredBy(WellKnownPipelineSteps.Deploy);
    return step;
});

builder.Pipeline.AddPipelineConfiguration(context =>
{
    var cleanupStep = context.Steps.SingleOrDefault(s => s.Name.StartsWith("delete-") && s.Name.EndsWith("-acr"));

    var deployPrerequisites = context.Steps.Where(s =>
        cleanupStep is not null &&
        s != cleanupStep &&
        s.RequiredBySteps.Contains(WellKnownPipelineSteps.Deploy));

    foreach (var step in deployPrerequisites)
    {
        cleanupStep!.DependsOn(step);
    }

    return Task.CompletedTask;
});

var auth0Authority = builder.AddParameter("auth0-authority");
var auth0Audience = builder.AddParameter("auth0-audience");
var auth0ClientId = builder.AddParameter("auth0-client-id");
var auth0ClientSecret = builder.AddParameter("auth0-client-secret", secret: true);

var azureSql = builder.AddAzureSqlServer("azuresql");

if (builder.ExecutionContext.IsRunMode)
{
    var sqlPassword = builder.AddParameter("sqlpassword", secret: true);
    azureSql.RunAsContainer(container =>
    {
        container
            .WithImageTag("2025-latest")
            .WithLifetime(ContainerLifetime.Persistent)
            .WithDataVolume()
            .WithHostPort(14330)
            .WithPassword(sqlPassword)
            ;
    });
}

var appDb = azureSql.AddDatabase("appdb");

var ghcrEndpoint = builder.AddParameter("ghcr-endpoint", "ghcr.io");
var githubUsername = builder.AddParameter("github-username");
#pragma warning disable ASPIRECOMPUTE003
var ghcr = builder.AddContainerRegistry("ghcr", ghcrEndpoint, githubUsername);
#pragma warning restore ASPIRECOMPUTE003

var legacyDb = builder.AddParameter("LegacySourceDb", true).AsOptional();

#pragma warning disable ASPIRECOMPUTE003
var coreApi = builder.AddDotnetProject("coreapi", "../MyStash.CoreApi/MyStash.CoreApi.csproj")
    .WithContainerRegistry(ghcr)
    .WithReference(appDb)
    .PublishAsAzureContainerApp((infra, app) =>
    {
        app.Template.Scale.MinReplicas = 0;
    })
    .WithEnvironment("Auth0__Authority", auth0Authority)
    .WithEnvironment("Auth0__Audience", auth0Audience)
    .WaitFor(appDb)
    ;

if (legacyDb.Resource.TryGetCurrentValue(out _))
{
    coreApi.WithEnvironment("ConnectionStrings__LegacySourceDb", legacyDb);
}


var blazorBff = builder.AddDotnetProject("blazor-bff", "../MyStash.BlazorBff/MyStash.BlazorBff.csproj")
    .WithContainerRegistry(ghcr)
    .WithReference(coreApi)
    .PublishAsAzureContainerApp((infra, app) =>
    {
        app.Template.Scale.MinReplicas = 0;
    })
    .WithEnvironment("Auth0__Authority", auth0Authority)
    .WithEnvironment("Auth0__Audience", auth0Audience)
    .WithEnvironment("Auth0__ClientId", auth0ClientId)
    .WithEnvironment("Auth0__ClientSecret", auth0ClientSecret)
    .WaitFor(coreApi)
    ;

var gatewayProjectPath = "../MyStash.WebGateway";

if (builder.ExecutionContext.IsRunMode)
{
    // Watch Tailwind CSS changes during local development
    builder
        .AddExecutable(
            name: "tailwind-watch",
            command: "tailwindcss",
            workingDirectory: "../MyStash.WebGateway",
            args: ["-i", "Styles/app.css", "-o", "wwwroot/css/app.css", "--watch"])
        .ExcludeFromManifest();
}

var gateway = builder.AddDotnetProject("htmx-gateway", $"{gatewayProjectPath}/MyStash.WebGateway.csproj")
    .WithContainerRegistry(ghcr)
    .WithReference(blazorBff)
    .PublishAsAzureContainerApp((infra, app) =>
    {
        app.Template.Scale.MinReplicas = 0;
    })
    .WaitFor(blazorBff)
    .WithExternalHttpEndpoints()
    ;
#pragma warning restore ASPIRECOMPUTE003

foreach (var resource in builder.Resources)
{
    var httpEndpoints = resource.Annotations
        .OfType<EndpointAnnotation>()
        .Where(e => string.Equals(e.UriScheme, "http", StringComparison.OrdinalIgnoreCase))
        .ToList();

    foreach (var endpoint in httpEndpoints)
    {
        resource.Annotations.Remove(endpoint);
    }
}

builder.Build().Run();
