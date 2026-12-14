// FleetCheck hosting (SPEC 11, 11.1): one Container Apps environment on the consumption plan with one app,
// fleetcheck-web, of two containers:
//   - web: Nginx with the Vue app, behind the public HTTPS ingress, forwards /api to the API;
//   - api: the ASP.NET Core API, which only Nginx can reach.
// The app scales to zero. Deployed into an existing resource group by .github/workflows/main.yml:
//   az deployment group create -g rg-fleetcheck -f infra/main.bicep -p apiImage=... webImage=... databaseConnectionString=... jwtSigningKey=...
//     fleetAdminEmail=... fleetAdminInitialPassword=...

@description('Region. Defaults to the resource group\'s.')
param location string = resourceGroup().location

@description('API image, e.g. ghcr.io/<owner>/fleetcheck-api:<commit sha>.')
param apiImage string

@description('Web (Nginx) image, e.g. ghcr.io/<owner>/fleetcheck-web:<commit sha>.')
param webImage string

@description('PostgreSQL connection string (Neon\'s postgresql:// URL or Npgsql keyword format). Stored only as a Container Apps secret.')
@secure()
param databaseConnectionString string

@description('Access token signing key, base64, at least 32 bytes (FR-A2). Anyone with it can sign a token for any user, so it is stored only as a Container Apps secret.')
@secure()
param jwtSigningKey string

@description('FleetAdmin\'s email (SPEC FR-A4): the Super Admin the API creates at start-up when no platform user has it. Treated as a secret, so stored only as a Container Apps secret.')
@secure()
param fleetAdminEmail string

@description('FleetAdmin\'s initial password (SPEC FR-A4), used only when FleetAdmin is created; changed by Hugo on the profile page afterwards. Stored only as a Container Apps secret.')
@secure()
param fleetAdminInitialPassword string

param environmentName string = 'fleetcheck-env'
param logAnalyticsName string = 'fleetcheck-logs'
param webAppName string = 'fleetcheck-web'

var apiPort = 8081

// Container logs (SPEC FR-L4: structured logs, searchable in Azure). The daily cap keeps ingestion
// inside the monthly free allowance (0.15 GB a day is about 4.5 GB a month).
resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: logAnalyticsName
  location: location
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: 30
    workspaceCapping: {
      dailyQuotaGb: json('0.15')
    }
  }
}

// No workload profiles: a consumption-only environment, billed per use, with scale to zero.
resource environment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: environmentName
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logs.properties.customerId
        sharedKey: logs.listKeys().primarySharedKey
      }
    }
  }
}

// One app, so one request wakes both containers together. As two apps the API woke only after the page had loaded.
// 1 vCPU and 2 GiB in all: the free grant covers about 50 hours awake a month.
resource web 'Microsoft.App/containerApps@2024-03-01' = {
  name: webAppName
  location: location
  properties: {
    managedEnvironmentId: environment.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'http'
        // Plain HTTP requests are redirected to HTTPS.
        allowInsecure: false
      }
      secrets: [
        {
          name: 'db-connection'
          value: databaseConnectionString
        }
        {
          name: 'jwt-signing-key'
          value: jwtSigningKey
        }
        {
          name: 'fleetadmin-email'
          value: fleetAdminEmail
        }
        {
          name: 'fleetadmin-initial-password'
          value: fleetAdminInitialPassword
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'web'
          image: webImage
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            {
              // The API container below, in the same app (frontend/nginx/default.conf.template).
              name: 'API_UPSTREAM'
              value: 'http://127.0.0.1:${apiPort}'
            }
            {
              // Only the Container Apps ingress reaches this container, and it appends the client's address
              // as the rightmost X-Forwarded-For entry and overwrites X-Forwarded-Proto (https://learn.microsoft.com/en-us/azure/container-apps/ingress-overview,
              // "HTTP headers", checked 2026-12-04). Azure does not document the ingress's own addresses,
              // so every peer is trusted for that one entry (frontend/nginx/default.conf.template).
              name: 'TRUSTED_PROXY'
              value: '0.0.0.0/0'
            }
            {
              // For when uploads are switched on here; the public demo takes none. Pictures of at most 1 MB (Hugo, 2026-12-14): 1 MB, the 200 KB small picture sent with
              // it and the form around both. An organisation's own limit above 1 MB has no effect here.
              name: 'UPLOAD_LIMIT'
              value: '1300k'
            }
          ]
        }
        {
          // Beside Nginx and not behind an ingress of its own, so the internet cannot reach it. No startup or readiness
          // probe on purpose: either would hold the page back until the API is up, where the page can say that the demo is waking.
          name: 'api'
          image: apiImage
          resources: {
            cpu: json('0.75')
            memory: '1.5Gi'
          }
          probes: [
            {
              // Restarts an API that no longer takes connections.
              type: 'Liveness'
              tcpSocket: {
                port: apiPort
              }
              // The first check after a minute, and a restart after ten failures in a row: far longer than a start takes.
              initialDelaySeconds: 60
              periodSeconds: 10
              failureThreshold: 10
            }
          ]
          env: [
            {
              // The containers of one app share their ports, and Nginx has 8080.
              name: 'ASPNETCORE_HTTP_PORTS'
              value: string(apiPort)
            }
            {
              // Read by EF Core as ConnectionStrings:Default; the value comes from the secret above.
              name: 'ConnectionStrings__Default'
              secretRef: 'db-connection'
            }
            {
              // Read by the API as Jwt:SigningKey; it does not start without a usable key.
              name: 'Jwt__SigningKey'
              secretRef: 'jwt-signing-key'
            }
            {
              // Read by the API as FleetAdmin:Email and FleetAdmin:InitialPassword (FleetAdminOptions); it does not
              // start if only one is set or a value is bad.
              name: 'FleetAdmin__Email'
              secretRef: 'fleetadmin-email'
            }
            {
              name: 'FleetAdmin__InitialPassword'
              secretRef: 'fleetadmin-initial-password'
            }
            {
              // Demo mode (FR-A4): this deployment is the public demo, so it seeds the demo accounts.
              // Off by default in appsettings.json, so a deployment that is not the demo seeds nothing.
              name: 'Demo__Enabled'
              value: 'true'
            }
          ]
        }
      ]
      scale: {
        minReplicas: 0
        maxReplicas: 1
      }
    }
  }
}

@description('Public host name of the app, e.g. fleetcheck-web.<id>.australiaeast.azurecontainerapps.io.')
output webFqdn string = web.properties.configuration.ingress.fqdn
