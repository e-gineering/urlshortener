# URL Shortener

A .NET 10 web application for shortening URLs with QR code generation capabilities, built with ASP.NET Core and Azure Table Storage.

See AGENTS.md for guidance on working with AI coding agents in this repository.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Azurite](https://github.com/Azure/Azurite), the local Azure Storage emulator (for local development)
- Optional: Visual Studio 2022 or later, or VS Code with the C# Dev Kit extension

## Local Development

### 1. Start Azurite

The app stores URLs in Azure Table Storage. Locally, it uses Azurite on port 10002. You must start Azurite yourself before you run the app, and leave it running. Running the app does not start Azurite, including from Visual Studio, because this project does not configure an Azurite service dependency. Use any one of these options:

- **Copy included with Visual Studio:** run `azurite.exe --location <folder>` from `C:\Program Files\Microsoft Visual Studio\<version>\<edition>\Common7\IDE\Extensions\Microsoft\Azure Storage Emulator`.
- **npm:** `npm install -g azurite`, then `azurite --location ~/.azurite`
- **Docker:** `docker run -p 10000:10000 -p 10001:10001 -p 10002:10002 mcr.microsoft.com/azure-storage/azurite`

The `--location` folder is where Azurite saves its data. Use a folder outside the repository so that your test data is kept between runs and is not committed.

### 2. Configuration

`Egineering.UrlShortener/appsettings.Development.json` is already set up for local development:

- `ConnectionStrings:AzureStorage` is `UseDevelopmentStorage=true`, which points at Azurite.
- `SecurityToken` is `super_secret`. Enter this value on the `/setup` page, or send it in the `Authorization` header when you call the write endpoints.
- `QRCodeTheme` (optional) controls how QR codes look.

Sign-in with Azure AD works locally with no extra setup. The tenant ID and client ID are in `appsettings.json`, and the app registration allows `http://localhost:8080` as a redirect address. See [Sign-in](#sign-in).

To use different values without changing the file, use user secrets. User secrets override `appsettings.Development.json`:

```bash
cd Egineering.UrlShortener
dotnet user-secrets set "SecurityToken" "your-security-token"
```

### 3. Run the application

`Egineering.UrlShortener/Properties/launchSettings.json` sets `ASPNETCORE_ENVIRONMENT` to `Development` and sets the ports. Port 8080 is used because Windows (Hyper-V) reserves many of the default ports.

**Important:** the app must run in the Development environment. In any other environment it does not load `appsettings.Development.json`. It then uses the production table URL from `appsettings.json` and tries to sign in to Azure with your own credentials. When the app starts, check that the log says `Hosting environment: Development`. Do not pass `--no-launch-profile` unless you also set `ASPNETCORE_ENVIRONMENT=Development` yourself.

#### Option 1: Using .NET CLI (Recommended)

```bash
dotnet run --project Egineering.UrlShortener
```

This uses the `http` profile and starts the app at `http://localhost:8080`. To also use HTTPS on `https://localhost:8081`, add `--launch-profile https`.

#### Option 2: Using Visual Studio

1. Open `Egineering.UrlShortener.sln`
2. Set `Egineering.UrlShortener` as the startup project
3. Choose the `http` or `https` profile, then press F5 or click the Run button

#### Option 3: Using VS Code

1. Open the workspace folder
2. Press F5 or use the Run and Debug panel
3. Select the C# debugger, then the `http` or `https` launch profile

## Accessing the Application

- **Main Page**: `http://localhost:8080/` - View all shortened URLs
- **Setup Page**: `http://localhost:8080/setup` - Configure security key
- **Sign in / sign out**: the link and button in the page header (`GET /login` and `POST /logout`)
- **Scalar API reference**: `http://localhost:8080/scalar` (Development mode only)
- **OpenAPI document**: `http://localhost:8080/openapi/v1.json` (Development mode only)

## Sign-in

People in the E-gineering tenant can sign in with their Microsoft work account. Sign-in is optional: anonymous visitors can still see public URLs and follow short links. Signed-in users can generate QR codes for any text (`POST /api/qr`). More features that need sign-in are added in later issues (#3, #19).

- `GET /login` starts sign-in and returns to `/` afterward.
- `POST /logout` signs out of this app only, then returns to `/`. The user's Microsoft sign-in in the browser is not affected, so Outlook, Teams and other Microsoft sites stay signed in, and "Sign in" signs the user straight back in without a password. It requires an antiforgery token in the `__RequestVerificationToken` form field, so another site cannot sign a user out. Without a valid token it returns 400.
- `GET /api/me` returns `{ "name": "...", "username": "...", "antiforgeryToken": "..." }` for the signed-in user, or 401 if no one is signed in. The page uses it to show "Sign in", or the user's name and a "Sign out" button in a form that carries the token.
- The sign-in cookie is `HttpOnly` and `SameSite=Lax`.
- The shared `SecurityToken` still works for scripts and API clients.

`login` and `logout` are reserved paths. A short URL with one of these vanities, or with `setup`, cannot be reached.

### How it works

The app uses Microsoft.Identity.Web (OpenID Connect). It only signs people in and does not call other APIs, so Microsoft sends a signed ID token straight back to `/signin-oidc` in a form POST. The app needs **no client secret or certificate**, and there is nothing in Key Vault for sign-in.

The settings are in the `AzureAd` section of `appsettings.json`. None of them are secrets:

| Setting | Value |
| --- | --- |
| `Instance` | `https://login.microsoftonline.com/` |
| `TenantId` | `c396bef6-8e08-40ab-b4f7-02d01fb0b6ce` (E-gineering) |
| `ClientId` | `eaf99c69-6d23-4bb8-bac6-8a1f14bc4fa6` |

### App registration

The app registration is `E-g URL Shortener` in the E-gineering tenant:

- **Supported accounts:** this organization only.
- **Redirect URIs (Web):** `/signin-oidc` and `/signout-callback-oidc` on `https://u.eginc.io`, `https://as-eastus-eg-urlshortener-01.azurewebsites.net` and `http://localhost:8080`.
- **Front-channel logout URL:** `https://u.eginc.io/signout-oidc`.
- `/signout-callback-oidc` and the front-channel logout URL are only used if the app also signs out of Microsoft. It currently does not, but they are kept so that full sign-out is easy to turn back on.
- **Implicit grant:** ID tokens on, access tokens off.
- **API permissions:** Microsoft Graph `User.Read` (delegated). Each user sees a one-time consent prompt the first time they sign in, unless an admin grants consent for the tenant.

To run the app at another address, add that address's `/signin-oidc` and `/signout-callback-oidc` to the redirect URIs. Owners of the app registration can change it in the Azure portal under **Microsoft Entra ID > App registrations**.

## API Usage

### QR Codes

**QR code for an existing short URL.** Anyone can call this. The QR code always contains the official address from the `PublicBaseUrl` setting (`https://u.eginc.io` in production), followed by the vanity. It never uses the address the request was sent to. Returns 404 if the vanity does not exist. Looking up the vanity does not count as a visit.

```bash
curl -o assets.png https://u.eginc.io/api/urls/assets/qr
```

**QR code for any text.** This requires a signed-in user or the shared token in the `Authorization` header. Without either it returns 401. A signed-in user (the sign-in cookie) must also send the antiforgery token from `/api/me` in the `RequestVerificationToken` header, or the request returns 400. Base64 encode the text (as UTF-8) and send it in the `url` field:

```bash
curl -o qr.png https://u.eginc.io/api/qr -X POST   -H 'content-type: application/json' -H "Authorization: $TOKEN"   -d '{"url":"d3d3LmUtZ2luZWVyaW5nLmNvbS9jb250YWN0LXVz"}'
```

The older `GET /api/qr/{url}` endpoint was removed. Base64 text can contain `/`, so some inputs did not match the route.

## Deployment

GitHub Actions (`.github/workflows/deploy.yml`) builds every pull request and deploys every push to `main` to the Azure App Service `as-eastus-eg-urlshortener-01`. The workflow signs in to Azure with OpenID Connect, so no Azure credentials are stored in GitHub.

The App Service uses its system-assigned managed identity for both storage and secrets:

- **Storage:** `ConnectionStrings:AzureStorage` in `appsettings.json` is the table endpoint URL, `https://saeastusegurlshortener01.table.core.windows.net`. This is not a secret. When the setting is a URL, the app signs in to Table Storage with its managed identity instead of using an account key. Locally, `appsettings.Development.json` sets it to a connection string, such as `UseDevelopmentStorage=true` for Azurite.
- **Security token:** the App Service app setting `SecurityToken` is a Key Vault reference to the secret `SecurityToken` in `kv-eg-urlshortener-01`. To change the token, update it in Key Vault and restart the App Service.
- **Sign-in:** needs no App Service settings or secrets. The non-secret `AzureAd` settings are in `appsettings.json`. See [Sign-in](#sign-in).

Other non-secret settings (such as `PublicBaseUrl` and `QRCodeTheme`) are also in `appsettings.json`.

### One-time setup

These commands create the setup. Run them in bash. Sign in to the Azure CLI and the GitHub CLI first.

```bash
RG=rg-urlshortener-eastus-01
APP=as-eastus-eg-urlshortener-01
KV=kv-eg-urlshortener-01
STORAGE=saeastusegurlshortener01
REPO=e-gineering/urlshortener
SUB=$(az account show --query id -o tsv)
TENANT=$(az account show --query tenantId -o tsv)

# Key Vault with RBAC, and permission for you to write secrets
az keyvault create -g $RG -n $KV -l eastus --enable-rbac-authorization true
KV_ID=$(az keyvault show -n $KV --query id -o tsv)
az role assignment create --assignee $(az ad signed-in-user show --query id -o tsv) \
  --role "Key Vault Secrets Officer" --scope $KV_ID

# Secret (enter the value at the prompt so it is not saved in shell history)
read -rsp "Security token: " V; az keyvault secret set --vault-name $KV -n SecurityToken --value "$V" -o none; echo

# App Service managed identity can read the secret and the URL table
PRINCIPAL=$(az webapp identity assign -g $RG -n $APP --query principalId -o tsv)
az role assignment create --assignee-object-id $PRINCIPAL --assignee-principal-type ServicePrincipal \
  --role "Key Vault Secrets User" --scope $KV_ID
az role assignment create --assignee-object-id $PRINCIPAL --assignee-principal-type ServicePrincipal \
  --role "Storage Table Data Contributor" \
  --scope $(az storage account show -g $RG -n $STORAGE --query id -o tsv)
az webapp config appsettings set -g $RG -n $APP --settings \
  "SecurityToken=@Microsoft.KeyVault(VaultName=$KV;SecretName=SecurityToken)"

# Identity for GitHub Actions. Azure accepts it only from the "production" environment of this repo.
CLIENT_ID=$(az ad app create --display-name sp-eg-urlshortener-github-deploy --query appId -o tsv)
az ad sp create --id $CLIENT_ID
az ad app federated-credential create --id $CLIENT_ID --parameters "{
  \"name\": \"github-urlshortener-production\",
  \"issuer\": \"https://token.actions.githubusercontent.com\",
  \"subject\": \"repo:$REPO:environment:production\",
  \"audiences\": [\"api://AzureADTokenExchange\"]
}"
az role assignment create --assignee $CLIENT_ID --role "Website Contributor" \
  --scope $(az webapp show -g $RG -n $APP --query id -o tsv)

# GitHub environment and variables used by the workflow.
# The variables are set on the environment, so only the deploy job can read them.
gh api -X PUT repos/$REPO/environments/production
gh variable set AZURE_CLIENT_ID -R $REPO --env production -b $CLIENT_ID
gh variable set AZURE_TENANT_ID -R $REPO --env production -b $TENANT
gh variable set AZURE_SUBSCRIPTION_ID -R $REPO --env production -b $SUB

# Remove your own write access to secrets when you are done
az role assignment delete --assignee $(az ad signed-in-user show --query id -o tsv) \
  --role "Key Vault Secrets Officer" --scope $KV_ID
```

### Identities and access

| Identity | Name | Access |
| --- | --- | --- |
| GitHub Actions deploy | App registration `sp-eg-urlshortener-github-deploy` | `Website Contributor` on `as-eastus-eg-urlshortener-01` only. Azure accepts its sign-in only from the `production` environment of `e-gineering/urlshortener`. It has no client secret. |
| Sign-in | App registration `E-g URL Shortener` | Signs users in to the app with Microsoft Graph `User.Read`. It has no client secret or certificate. |
| App Service | System-assigned managed identity of `as-eastus-eg-urlshortener-01` | `Key Vault Secrets User` on `kv-eg-urlshortener-01` and `Storage Table Data Contributor` on `saeastusegurlshortener01`. Azure deletes it when the App Service is deleted. |

## Project Structure

- **Egineering.UrlShortener** - Main web application (ASP.NET Core)
- **Egineering.UrlShortener.Services** - Business logic and Azure Table Storage service
- **wwwroot** - Static files (HTML, CSS, JavaScript)

## Technology Stack

- **.NET 10** - Runtime and framework
- **ASP.NET Core** - Web framework
- **Azure Table Storage** - URL mapping storage
- **Material Components for the Web** - UI components
- **QRCoder** - QR code generation (assumed from QR functionality)

## Troubleshooting

### Socket Access Error / Port Restrictions

If you encounter "An attempt was made to access a socket in a way forbidden by its access permissions":

**Windows users**: This is caused by Hyper-V reserving port ranges. Use the explicit port configuration:

```bash
dotnet run --project Egineering.UrlShortener/Egineering.UrlShortener.csproj --urls "http://localhost:8080;https://localhost:8081"
```

To check which ports are reserved on your system:
```bash
netsh interface ipv4 show excludedportrange protocol=tcp
```

### Azure Storage Connection Issues

If you see connection errors, verify:
- Your connection string is correctly configured
- Azure Storage account is accessible
- For local development, Azurite emulator is running

### Missing Dependencies

Run `dotnet restore` to ensure all NuGet packages are installed.
