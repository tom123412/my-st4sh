# MyStash

MyStash is an Aspire-based personal finance application. It uses a static HTMX frontend, an ASP.NET Core BFF for Auth0 authentication and server-rendered fragments, a versioned OData Core API, and SQL Server.

## Current status

| Area | Status |
| --- | --- |
| Aspire AppHost and service orchestration | Implemented |
| Local SQL Server container with persistent data | Implemented |
| EF Core migrations and transaction balance trigger | Implemented |
| Auth0 Authorization Code login and logout | Implemented |
| Authenticated BFF-to-Core-API access-token flow | Implemented |
| Account and transaction OData queries | Implemented |
| Transaction create, read, and delete operations | Implemented |
| Static HTMX/Tailwind frontend | Implemented |
| Six-month transaction view | Implemented |
| Azure Container Apps, Azure SQL, and Static Web Apps deployment | Configured in the AppHost |
| Automated test suite | Not currently included |

## Solution layout

- `MyStash.AppHost` - Aspire orchestration, local SQL Server container, and Azure deployment pipeline.
- `MyStash.CoreApi` - Authenticated EF Core and OData API for accounts and transactions.
- `MyStash.BlazorBff` - Auth0 web authentication and server endpoints that proxy HTML fragments and access tokens.
- `MyStash.Htmx` - Static HTMX and Tailwind frontend served locally by the SWA CLI.
- `MyStash.ServiceDefaults` - Shared Aspire observability and service configuration.
- `MyStash.slnx` - Solution file.

## Architecture

```text
Browser
  |
  +--> HTMX static frontend (port 4280)
          |
          +--> Blazor BFF
                  |
                  +--> Auth0 (Authorization Code flow)
                  |
                  +--> Core API (JWT bearer authentication)
                          |
                          +--> Azure SQL / SQL Server container
```

The BFF owns the browser session and forwards an Auth0 access token to the Core API. The Core API resolves the signed-in user's email and restricts account and transaction data to accounts linked to that email.

## Prerequisites

- .NET SDK 11
- Docker for the local SQL Server container
- Node.js and npm
- Aspire CLI
- An Auth0 tenant with:
  - A Regular Web Application
  - An API audience
  - Authorization Code grant enabled
- Azure CLI and SWA CLI for Azure deployment

Install frontend dependencies (the Dev Container does this automatically when it is created):

```sh
npm ci --prefix MyStash.Htmx
```

## Configure Auth0

Create an Auth0 API and Regular Web Application, then set these parameters for the AppHost:

```sh
dotnet user-secrets set "Parameters:sql-password" "A-strong-local-password" --project MyStash.AppHost
dotnet user-secrets set "Parameters:auth0-authority" "https://YOUR_TENANT.auth0.com/" --project MyStash.AppHost
dotnet user-secrets set "Parameters:auth0-audience" "https://my-stash-api" --project MyStash.AppHost
dotnet user-secrets set "Parameters:auth0-client-id" "YOUR_CLIENT_ID" --project MyStash.AppHost
dotnet user-secrets set "Parameters:auth0-client-secret" "YOUR_CLIENT_SECRET" --project MyStash.AppHost
```

The authority must be an absolute HTTPS URL. The audience must match the identifier configured on the Auth0 API.

Add this callback URL to the Auth0 application:

```text
https://HOST/api/bff/callback
```

Add the frontend origin to the application's allowed logout URLs.

For GitHub Codespaces, the local frontend URL format is:

```text
https://CODESPACE_NAME-4280.GITHUB_CODESPACES_PORT_FORWARDING_DOMAIN
```

The BFF callback route is `/api/bff/callback`.

## Run locally

From the repository root:

```sh
aspire run --project MyStash.AppHost/MyStash.AppHost.csproj
```

The AppHost starts:

- SQL Server on local port `14330`
- The Core API
- The Blazor BFF
- The Tailwind watcher
- The HTMX frontend on port `4280`
- The Aspire dashboard

Use the Aspire dashboard for resource endpoints and logs.

## Frontend routes

| Route | Description |
| --- | --- |
| `/` | Static landing page and navigation |
| `/transactions` | Authenticated transaction view |
| `/api/bff/login` | Starts Auth0 login |
| `/api/bff/logout` | Ends the Auth0 and cookie sessions |
| `/api/bff/fragments/catalog` | Server-rendered catalog fragment |
| `/api/bff/fragments/transactions` | Transactions from the past six months |

The `/transactions` page redirects signed-out users to login and returns them to that page after authentication.

## Core API

All Core API data routes require authentication and an email claim.

| Method | Route | Description |
| --- | --- | --- |
| `GET` | `/api/core/odata/Accounts` | Query linked accounts |
| `GET` | `/api/core/odata/Transactions` | Query linked transactions |
| `GET` | `/api/core/odata/Transactions({id})` | Get one linked transaction |
| `POST` | `/api/core/odata/Transactions` | Create a transaction |
| `DELETE` | `/api/core/odata/Transactions({id})` | Delete a linked transaction |

Account and transaction collections support OData metadata, version `1.0`, filtering, sorting, selection, counting, and a maximum top value of `100`. API versioning accepts the `api-version=1.0` query parameter or `X-Api-Version` header.

In Development, interactive API documentation is available at `/scalar`. OpenAPI is also available under `/openapi/v1.json`.

Example `.http` requests are maintained in [MyStash.CoreApi.http](/workspaces/my-st4sh/MyStash.CoreApi/MyStash.CoreApi.http).

## Database

The Core API applies EF Core migrations at startup. The migrations create the account, category, category type, transaction, and user schema, and add a SQL Server trigger that recalculates transaction row indexes and balances for affected accounts after inserts, updates, or deletes.

The local SQL Server container uses a named data volume, so transaction data persists across AppHost restarts.

## Deployment

The AppHost configures an Azure Container Apps environment and Azure deployment steps for:

- The Core API and BFF
- Azure SQL
- Azure Static Web Apps for the HTMX frontend
- Azure Container Registry

Run the Aspire deployment pipeline from the AppHost directory:

```sh
cd MyStash.AppHost
aspire deploy
```

Before deployment, ensure:

- Azure CLI is installed and authenticated
- Bicep support is available
- SWA CLI is installed
- Auth0 and SQL parameters are configured
- Frontend dependencies are installed

## Development checks

Build the solution:

```sh
dotnet build MyStash.slnx
```

Build the frontend assets:

```sh
cd MyStash.Htmx
npm run build
```

There is currently no automated test project or test command in the solution.

## Dev Container and certificates

The repository supports the Aspire Dev Container experience. The container includes Docker-in-Docker and .NET tooling. Trust local HTTPS certificates with:

```sh
aspire certs trust --non-interactive
```

The local frontend uses HTTP on port `4280` in the current AppHost configuration.

## Project policies

- [Code of Conduct](CODE_OF_CONDUCT.md)
- [Security Policy](SECURITY.md)
- [License](LICENSE)
