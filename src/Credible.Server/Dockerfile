#See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER app
WORKDIR /app

EXPOSE 80
EXPOSE 443

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build

ARG NODE_VERSION=24
RUN curl -fsSL https://deb.nodesource.com/setup_${NODE_VERSION}.x | bash -
RUN apt-get update && \
    apt-get install -y nodejs && \
    rm -rf /var/lib/apt/lists/*

ARG BUILD_CONFIGURATION=Release
# The version of the assemblies (MinVer can't read it from the git tags here, as .git isn't copied)
ARG VERSION
WORKDIR /src
COPY ["global.json", "."]
COPY ["Directory.Build.props", "."]
COPY ["Directory.Build.targets", "."]
COPY ["Directory.Packages.props", "."]
COPY ["nuget.config", "."]
COPY ["src/Credible.Server/Credible.Server.csproj", "src/Credible.Server/"]
COPY ["src/Credible.Server.UI/Credible.Server.UI.csproj", "src/Credible.Server.UI/"]
COPY ["src/Credible.ServiceDefaults/Credible.ServiceDefaults.csproj", "src/Credible.ServiceDefaults/"]
COPY ["src/Credible.Shared/Credible.Shared.csproj", "src/Credible.Shared/"]
COPY ["src/Credible.Transforms/Credible.Transforms.csproj", "src/Credible.Transforms/"]
RUN dotnet restore "./src/Credible.Server/Credible.Server.csproj"
COPY . .
WORKDIR "/src/src/Credible.Server"
RUN dotnet build "./Credible.Server.csproj" -c $BUILD_CONFIGURATION -o /app/build -p:MinVerVersionOverride=$VERSION

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
ARG VERSION
RUN dotnet publish "./Credible.Server.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false -p:MinVerVersionOverride=$VERSION

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Credible.Server.dll"]
