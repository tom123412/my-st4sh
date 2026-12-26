using Asp.Versioning;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OData;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using MyStash.CoreApi.Data;
using MyStash.CoreApi.Features.Accounts;
using MyStash.CoreApi.Features.Transactions;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

var auth0Authority = builder.Configuration["Auth0:Authority"];
if (!Uri.TryCreate(auth0Authority, UriKind.Absolute, out var authorityUri)
    || authorityUri.Scheme != Uri.UriSchemeHttps)
{
    throw new InvalidOperationException("Auth0:Authority must be configured as an absolute HTTPS URL.");
}

var auth0Audience = builder.Configuration["Auth0:Audience"];
if (string.IsNullOrWhiteSpace(auth0Audience))
{
    throw new InvalidOperationException("Auth0:Audience must be configured.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = authorityUri.ToString();
        options.Audience = auth0Audience;
    });

builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
    .RequireAuthenticatedUser()
    .Build());

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi("v1", ConfigureOpenApi);
builder.Services.AddOpenApi("v2", ConfigureOpenApi);
builder.Services.AddOData();
builder.Services.AddValidation();
builder.Services
    .AddApiVersioning(options =>
    {
        options.ReportApiVersions = true;
        options.ApiVersionReader = ApiVersionReader.Combine(
            new QueryStringApiVersionReader(),
            new HeaderApiVersionReader("X-Api-Version"));
    })
    .AddApiExplorer(options =>
    {
        options.GroupNameFormat = "'v'VVV";
    })
    ;

builder.AddSqlServerDbContext<MyStashDbContext>("appdb", configureDbContextOptions: options =>
{
    options
        .UseAsyncSeeding(async (context, _, cancellationToken) =>
        {
            if (!context.Set<User>().Any())
            {
                context.Set<User>().Add(new User());
                await context.SaveChangesAsync(cancellationToken);
            }
        });
});
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<ITransactionService, TransactionService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MyStashDbContext>();
    await db.Database.MigrateAsync();
    await db.RunMultiTableMigrationAsync(builder.Configuration, app.Logger, app.Lifetime.ApplicationStopping);
}

app.MapDefaultEndpoints();

// Configure the HTTP request pipeline.
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapAccounts();
app.MapTransactions();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app
        .MapScalarApiReference("/scalar", options =>
        {
            foreach (var description in app.DescribeApiVersions())
            {
                options.AddDocument(description.GroupName, description.GroupName);
            }
        })
        .AllowAnonymous()
        ;
}

app.Run();

static void ConfigureOpenApi(OpenApiOptions options)
{
    // 1. Register the Bearer JWT security scheme on the OpenAPI document
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            ["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Enter your Auth0 JWT access token."
            }
        };

        return Task.CompletedTask;
    });

    // 2. Apply Bearer security and 401 responses to authenticated operations only
    options.AddOperationTransformer((operation, context, cancellationToken) =>
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        var hasAuthorize = metadata.OfType<IAuthorizeData>().Any();
        var isAnonymous = metadata.OfType<IAllowAnonymous>().Any();

        if (hasAuthorize && !isAnonymous)
        {
            operation.Responses ??= [];
            operation.Responses.TryAdd("401", new OpenApiResponse
            {
                Description = "Unauthorized"
            });
        }

        return Task.CompletedTask;
    });
}
