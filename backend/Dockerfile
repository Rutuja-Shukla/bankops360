# syntax=docker/dockerfile:1
# Multi-stage build for the BankOps 360 API (.NET 8).

# ---------- Build stage ----------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy only the project files first so that NuGet restore is cached.
COPY BankOps360.sln ./
COPY src/BankOps360.Domain/BankOps360.Domain.csproj src/BankOps360.Domain/
COPY src/BankOps360.Application/BankOps360.Application.csproj src/BankOps360.Application/
COPY src/BankOps360.Infrastructure/BankOps360.Infrastructure.csproj src/BankOps360.Infrastructure/
COPY src/BankOps360.API/BankOps360.API.csproj src/BankOps360.API/

RUN dotnet restore src/BankOps360.API/BankOps360.API.csproj

# Copy the remaining source and publish.
COPY src/ src/
RUN dotnet publish src/BankOps360.API/BankOps360.API.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Runtime stage ----------
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# The container listens on PORT (default 10000, the default port for Render Docker web services).
# Render can override PORT; ASPNETCORE_URLS is built from it at start time.
ENV PORT=10000 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true

COPY --from=build /app/publish ./

EXPOSE 10000

# Run as the non-root user that ships with the ASP.NET image.
USER $APP_UID

ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT} exec dotnet BankOps360.API.dll"]
