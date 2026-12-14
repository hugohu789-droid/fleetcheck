# API image. Build context: backend/.

# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, from the project files only, so the package layer is cached between code changes.
COPY Directory.Build.props Directory.Packages.props BannedSymbols.txt ./
COPY src/FleetCheck.Domain/FleetCheck.Domain.csproj src/FleetCheck.Domain/
COPY src/FleetCheck.Application/FleetCheck.Application.csproj src/FleetCheck.Application/
COPY src/FleetCheck.Infrastructure/FleetCheck.Infrastructure.csproj src/FleetCheck.Infrastructure/
COPY src/FleetCheck.Api/FleetCheck.Api.csproj src/FleetCheck.Api/
# Compiled to machine code ahead of time (ReadyToRun), for this image's own processor: the demo starts from zero, and
# compiling at start-up took about a third of the start.
RUN dotnet restore src/FleetCheck.Api/FleetCheck.Api.csproj --use-current-runtime -p:PublishReadyToRun=true

COPY src/ src/
# The image has no .git, so the commit is passed in; it ends up in the version that
# GET /api/health reports ("1.0.0+<sha>").
ARG SOURCE_REVISION=local
RUN dotnet publish src/FleetCheck.Api/FleetCheck.Api.csproj -c Release -o /app --no-restore \
    --use-current-runtime --self-contained false -p:PublishReadyToRun=true \
    -p:SourceRevisionId=${SOURCE_REVISION}
# For receipts and photos; made here because the runtime image has no shell to make it with.
RUN mkdir /files

# ---- migrations (docker build --target migrations) ----
# An EF Core migration bundle: one executable that applies the pending migrations and exits. It reads
# ConnectionStrings__Default the same way the API does (a Neon postgresql:// URL works too). Run by
# Docker Compose before the API starts, and by the main pipeline before each deploy.
FROM build AS migrations-build
COPY dotnet-tools.json ./
RUN dotnet tool restore
RUN dotnet ef migrations bundle --project src/FleetCheck.Infrastructure --startup-project src/FleetCheck.Api     --configuration Release --output /bundle/efbundle

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS migrations
WORKDIR /app
COPY --from=migrations-build /bundle/efbundle .
ENTRYPOINT ["./efbundle"]

# ---- runtime (default target: the last stage) ----
# Chiseled: no shell or package manager, runs as a non-root user, listens on 8080.
# "-extra" adds ICU and tzdata, needed for culture formatting and organisation time zones.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra
WORKDIR /app
COPY --from=build /app .
COPY THIRD_PARTY_NOTICES.md .
# Owned by the user the API runs as, so it can write there, also when a volume is mounted over it (a new Docker volume
# takes the owner of the folder it covers). Used only when Files__Path names it (compose.yaml), which the live demo does not.
COPY --from=build --chown=$APP_UID:$APP_UID /files /files
EXPOSE 8080
ENTRYPOINT ["dotnet", "FleetCheck.Api.dll"]
