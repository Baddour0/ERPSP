# ── Stage 1: Build ──────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy csproj and restore as distinct layers
COPY ["ERPSB.csproj", "./"]
RUN dotnet restore "ERPSB.csproj"

# Copy everything else and build
COPY . .
RUN dotnet build "ERPSB.csproj" -c Release -o /app/build
RUN dotnet publish "ERPSB.csproj" -c Release -o /app/publish /p:UseAppHost=false

# ── Stage 2: Run ────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Copy the published output from the build stage
COPY --from=build /app/publish .

# Expose port 5000 (which is what we use internally)
EXPOSE 5000
ENV ASPNETCORE_URLS=http://+:5000

# Start the application
ENTRYPOINT ["dotnet", "ERPSB.dll"]
