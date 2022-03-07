FROM mcr.microsoft.com/dotnet/aspnet:6.0 AS base
WORKDIR /app

VOLUME /app/data
VOLUME /app/logs

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
ENV ASPNETCORE_HTTPS_PORT=443
ENV ASPNETCORE_URLS=https://+:443;http://+:80

EXPOSE 80
EXPOSE 443

FROM mcr.microsoft.com/dotnet/sdk:6.0 AS build
WORKDIR /src
COPY ["src/Credible.Server/Credible.Server.csproj", "src/Credible.Server/"]
COPY ["src/Credible.Server.UI/Credible.Server.UI.csproj", "src/Credible.Server.UI/"]
COPY ["src/Credible.Shared/Credible.Shared.csproj", "src/Credible.Shared/"]
RUN dotnet restore "src/Credible.Server/Credible.Server.csproj"
COPY . .
WORKDIR "/src/src/Credible.Server"
RUN dotnet build "Credible.Server.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Credible.Server.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

ENTRYPOINT ["dotnet", "Credible.Server.dll"]
