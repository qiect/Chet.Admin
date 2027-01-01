FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
EXPOSE 8080
RUN apt-get update \
    && apt-get install --no-install-recommends --yes curl \
    && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["apps/admin-api/Directory.Build.props", "./"]
COPY ["apps/admin-api/Directory.Packages.props", "./"]
COPY ["apps/admin-api/global.json", "./"]
COPY [".editorconfig", "./"]
COPY ["apps/admin-api/src/", "./src/"]

RUN dotnet restore "src/Chet.Admin.Api/Chet.Admin.Api.csproj" \
    && dotnet restore "src/Chet.Admin.Worker/Chet.Admin.Worker.csproj"

RUN dotnet publish "src/Chet.Admin.Api/Chet.Admin.Api.csproj" \
    --configuration $BUILD_CONFIGURATION \
    --output /app/publish-api \
    --no-restore \
    /p:UseAppHost=false

RUN dotnet publish "src/Chet.Admin.Worker/Chet.Admin.Worker.csproj" \
    --configuration $BUILD_CONFIGURATION \
    --output /app/publish-worker \
    --no-restore \
    /p:UseAppHost=false

FROM runtime AS final
WORKDIR /app
COPY --from=build /app/publish-api .
COPY --from=build /app/publish-worker ./worker
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "Chet.Admin.Api.dll"]
