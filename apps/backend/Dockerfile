FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
EXPOSE 8080
RUN apt-get update \
    && apt-get install --no-install-recommends --yes curl \
    && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["Directory.Build.props", "./"]
COPY ["src/Chet.Admin.Api/Chet.Admin.Api.csproj", "src/Chet.Admin.Api/"]
COPY ["src/Chet.Admin.Application/Chet.Admin.Application.csproj", "src/Chet.Admin.Application/"]
COPY ["src/Chet.Admin.Domain/Chet.Admin.Domain.csproj", "src/Chet.Admin.Domain/"]
COPY ["src/Chet.Admin.Infrastructure/Chet.Admin.Infrastructure.csproj", "src/Chet.Admin.Infrastructure/"]
RUN dotnet restore "src/Chet.Admin.Api/Chet.Admin.Api.csproj"

COPY . .
RUN dotnet publish "src/Chet.Admin.Api/Chet.Admin.Api.csproj" \
    --configuration $BUILD_CONFIGURATION \
    --output /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM runtime AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Chet.Admin.Api.dll"]
