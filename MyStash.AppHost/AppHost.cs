using System.Diagnostics;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Pipelines;
using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.Provisioning;
using Azure.Provisioning.AppService;
using Azure.ResourceManager;
using Azure.ResourceManager.ContainerRegistry;
using Microsoft.Extensions.Logging;

var builder = DistributedApplication.CreateBuilder(args);

// Local run/debug pipelines don't include the provisioning steps listed in requiredBy.
if (builder.ExecutionContext.IsPublishMode)
{
    // Azure CLI installs Bicep lazily; initialize it once before parallel provisioning steps use it.
#pragma warning disable ASPIREPIPELINES001 // The pipeline API is required to order Bicep initialization before provisioning.
    // builder.Pipeline.AddStep(
    //     "ensure-bicep-cli",
    //     async context =>
    //     {
    //         await RunProcessAsync(
    //             fileName: "az",
    //             arguments: ["bicep", "install"],
    //             workingDirectory: builder.AppHostDirectory,
    //             logger: context.Logger,
    //             cancellationToken: context.CancellationToken);
    //     },
    //     requiredBy: new[]
    //     {
    //         "provision-swa-infra",
    //         "provision-azuresql",
    //         "provision-my-stash-acr",
    //         "provision-my-stash",
    //     });
#pragma warning restore ASPIREPIPELINES001
}

var acaEnv = builder.AddAzureContainerAppEnvironment("my-stash");


acaEnv.WithPipelineStepFactory(factoryContext =>
{
    var step = new PipelineStep
    {
        Name = $"delete-{acaEnv.Resource.Name}-acr",
        Description = "Deletes the ACR created for the Container Apps environment after deploy.",
        Action = async stepContext =>
        {
            // 1. Check if an explicit AzureContainerRegistryResource is attached,
            //    otherwise fall back to the default ACR Bicep output on the environment.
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

    // Find every step that marked itself as RequiredBy("deploy")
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

var sqlPassword = builder.AddParameter("sql-password", secret: true);
var auth0Authority = builder.AddParameter("auth0-authority");
var auth0Audience = builder.AddParameter("auth0-audience");
var auth0ClientId = builder.AddParameter("auth0-client-id");
var auth0ClientSecret = builder.AddParameter("auth0-client-secret", secret: true);

var azureSql = builder.AddAzureSqlServer("azuresql")
    .RunAsContainer(container =>
    {
        container
            .WithImageTag("2025-latest")
            .WithDataVolume() // Persists local dev data across restarts
            .WithPassword(sqlPassword)
            .WithHostPort(14330)
            ;
    })
    ;

var appDb = azureSql.AddDatabase("appdb");

var ghcrEndpoint = builder.AddParameter("ghcr-endpoint", "ghcr.io");
var githubUsername = builder.AddParameter("github-username");
#pragma warning disable ASPIRECOMPUTE003 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
var ghcr = builder.AddContainerRegistry("ghcr", ghcrEndpoint, githubUsername);
#pragma warning restore ASPIRECOMPUTE003 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

var legacyDb = builder.AddParameter("LegacySourceDb", true).AsOptional();

#pragma warning disable ASPIRECOMPUTE003 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
var coreApiBuilder = builder.AddDotnetProject("coreapi", "../MyStash.CoreApi/MyStash.CoreApi.csproj")
    .WithContainerRegistry(ghcr);
if (legacyDb.Resource.TryGetCurrentValue(out _))
{
    coreApiBuilder.WithEnvironment("ConnectionStrings__LegacySourceDb", legacyDb);
}

var coreApi = coreApiBuilder
    .WithReference(appDb)
    .WithEnvironment("Auth0__Authority", auth0Authority)
    .WithEnvironment("Auth0__Audience", auth0Audience)
    .WaitFor(appDb)
    .WithExternalHttpEndpoints()
    ;
#pragma warning restore ASPIRECOMPUTE003 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

#pragma warning disable ASPIRECOMPUTE003 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
var blazorBff = builder.AddDotnetProject("blazor-bff", "../MyStash.BlazorBff/MyStash.BlazorBff.csproj")
    .WithContainerRegistry(ghcr)
    .WithReference(coreApi)
    .WithEnvironment("Auth0__Authority", auth0Authority)
    .WithEnvironment("Auth0__Audience", auth0Audience)
    .WithEnvironment("Auth0__ClientId", auth0ClientId)
    .WithEnvironment("Auth0__ClientSecret", auth0ClientSecret)
    .WaitFor(coreApi)
    .WithExternalHttpEndpoints()
    ;
#pragma warning restore ASPIRECOMPUTE003 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

var frontendPath = Path.Combine(builder.AppHostDirectory, "../MyStash.Htmx");
var bffEndpoint = blazorBff.GetEndpoint("http");

var tailwind = builder.AddExecutable("tailwindcss", "npm", frontendPath)
    .WithArgs("run", "watch");

var swaNameOutput = new ProvisioningOutput("swaName", typeof(string));
var swaUrlOutput = new ProvisioningOutput("swaUrl", typeof(string));

var swaInfra = builder.AddAzureInfrastructure("swa-infra", infra =>
{
    var swa = new StaticSite("htmxfrontend")
    {
        Name = "htmx-frontend",
        Location = AzureLocation.EastAsia, // Closest SWA-supported region to Australia (or use WestUS2 / CentralUS)
        Sku = new AppServiceSkuDescription
        {
            Name = "Standard",
            Tier = "Standard",
        },
        BuildProperties = new StaticSiteBuildProperties
        {
            AppLocation = "./",
        }
    };
    infra.Add(swa);

    swaNameOutput.Value = swa.Name;
    swaUrlOutput.Value = swa.DefaultHostname;
    infra.Add(swaNameOutput);
    infra.Add(swaUrlOutput);
});

builder.AddExecutable("htmx-frontend", "swa", frontendPath)
    .WithArgs(context =>
    {
        context.Args.Add("start");
        context.Args.Add("dist");
        // context.Args.Add("--ssl");
        context.Args.Add("--port");
        context.Args.Add("4280");
        context.Args.Add("--api-devserver-url");
        context.Args.Add(ReferenceExpression.Create($"http://127.0.0.1:{bffEndpoint.Property(EndpointProperty.Port)}"));
    })
    .WithReference(blazorBff)
    .WaitFor(blazorBff)
    .WaitFor(tailwind)
    // .WithHttpsEndpoint(port: 4280, targetPort: 4280, isProxied: false, name: "https")
    .WithHttpEndpoint(port: 4280, targetPort: 4280, isProxied: false, name: "http")
    .WithPipelineStepFactory(factoryContext =>
    {
#pragma warning disable ASPIREPIPELINES001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        return new PipelineStep
        {
            Name = "deploy-frontend-swa",
            Description = "Deploys the static SPA to Azure Static Web Apps via SWA CLI.",
            DependsOnSteps = ["provision-swa-infra"], // Waits until Bicep creates the SWA resource
            RequiredBySteps = [WellKnownPipelineSteps.Deploy], // Runs automatically during `aspire deploy`
            Action = async stepContext =>
            {
                var swaNameRef = swaInfra.GetOutput("swaName");
                var swaName = await swaNameRef.GetValueAsync(stepContext.CancellationToken);
                if (string.IsNullOrWhiteSpace(swaName))
                {
                    throw new InvalidOperationException("The Static Web App name was not returned by infrastructure provisioning.");
                }

                var frontendDir = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "../MyStash.Htmx"));

                stepContext.Logger.LogInformation("Deploying SPA from {Dir} to Static Web App '{SwaName}'...", frontendDir, swaName);

                await RunProcessAsync(
                    fileName: "npm",
                    arguments: ["run", "build"],
                    workingDirectory: frontendDir,
                    logger: stepContext.Logger,
                    cancellationToken: stepContext.CancellationToken);

                // Run outside the artifact folder; the SWA deploy client rejects a working directory
                // that is identical to or contained within the app artifact folder.
                await RunProcessAsync(
                    fileName: "swa",
                    arguments:
                    [
                        "deploy",
                        "--app-location",
                        frontendDir,
                        "--output-location",
                        "dist",
                        "--app-name",
                        swaName,
                        "--env",
                        "production",
                    ],
                    workingDirectory: builder.AppHostDirectory,
                    logger: stepContext.Logger,
                    cancellationToken: stepContext.CancellationToken);
            }
        };
#pragma warning restore ASPIREPIPELINES001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
    });


builder.Build().Run();


static async Task RunProcessAsync(
    string fileName,
    IReadOnlyList<string> arguments,
    string workingDirectory,
    ILogger logger,
    CancellationToken cancellationToken)
{
    var psi = new ProcessStartInfo
    {
        FileName = fileName,
        WorkingDirectory = workingDirectory,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false
    };

    foreach (var argument in arguments)
    {
        psi.ArgumentList.Add(argument);
    }

    using var process = Process.Start(psi)
        ?? throw new InvalidOperationException($"Failed to start '{fileName}'. Ensure it is installed and on PATH.");

    process.OutputDataReceived += (_, e) => { if (e.Data is not null) logger.ProcessOutput(e.Data); };
    process.ErrorDataReceived += (_, e) => { if (e.Data is not null) logger.LogWarning("{Error}", e.Data); };
    process.BeginOutputReadLine();
    process.BeginErrorReadLine();

    await process.WaitForExitAsync(cancellationToken);

    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException($"Command '{fileName} {string.Join(" ", arguments)}' failed with exit code {process.ExitCode}.");
    }
}

internal static partial class DeployLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "{Output}")]
    public static partial void ProcessOutput(this ILogger logger, string output);
}