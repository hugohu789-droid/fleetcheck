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
RUN dotnet restore src/FleetCheck.Api/FleetCheck.Api.csproj

COPY src/ src/
# The image has no .git, so the commit is passed in; it ends up in the version that
# GET /api/health reports ("1.0.0+<sha>").
ARG SOURCE_REVISION=local
RUN dotnet publish src/FleetCheck.Api/FleetCheck.Api.csproj -c Release -o /app --no-restore \
    -p:SourceRevisionId=${SOURCE_REVISION}

# ---- runtime ----
# Chiseled: no shell or package manager, runs as a non-root user, listens on 8080.
# "-extra" adds ICU and tzdata, needed for culture formatting and organisation time zones.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "FleetCheck.Api.dll"]
