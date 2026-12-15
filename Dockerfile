# ---- Build stage: compile and publish with the .NET 7 SDK ----
FROM mcr.microsoft.com/dotnet/sdk:7.0 AS build
WORKDIR /src

# Restore first (layer-cached while only code changes).
COPY ["magenta-press.csproj", "./"]
RUN dotnet restore "magenta-press.csproj"

# Copy the rest and publish a release build.
COPY . .
RUN dotnet publish "magenta-press.csproj" -c Release -o /app/publish /p:UseAppHost=false

# ---- Runtime stage: smaller ASP.NET 7 runtime image ----
FROM mcr.microsoft.com/dotnet/aspnet:7.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Folder for uploaded images (mounted to a persistent volume in production).
RUN mkdir -p /app/uploads

# The app reads PORT and listens on http://0.0.0.0:$PORT (TLS is terminated by the host/reverse proxy).
ENV ASPNETCORE_ENVIRONMENT=Production
ENV PORT=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "MagentaPress.dll"]
