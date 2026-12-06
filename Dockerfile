FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/SmartQueue.Application/SmartQueue.Application.csproj src/SmartQueue.Application/
COPY src/SmartQueue.Infrastructure/SmartQueue.Infrastructure.csproj src/SmartQueue.Infrastructure/
COPY src/SmartQueue.Api/SmartQueue.Api.csproj src/SmartQueue.Api/
RUN dotnet restore src/SmartQueue.Api/SmartQueue.Api.csproj
COPY src/ src/
RUN dotnet publish src/SmartQueue.Api/SmartQueue.Api.csproj -c Release --no-restore -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /publish/ ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "SmartQueue.Api.dll"]
