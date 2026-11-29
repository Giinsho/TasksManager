# Stage 1: Restore, build, and publish
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Copy build props and project files for layer-cached restore
COPY ["Directory.Build.props", "./"]
COPY ["src/TasksManager.Domain/TasksManager.Domain.csproj", "src/TasksManager.Domain/"]
COPY ["src/TasksManager.Application/TasksManager.Application.csproj", "src/TasksManager.Application/"]
COPY ["src/TasksManager.Infrastructure/TasksManager.Infrastructure.csproj", "src/TasksManager.Infrastructure/"]
COPY ["src/TasksManager.Web/TasksManager.Web.csproj", "src/TasksManager.Web/"]
RUN dotnet restore "src/TasksManager.Web/TasksManager.Web.csproj"

# Copy source and publish
COPY ["src/", "src/"]
RUN dotnet publish "src/TasksManager.Web/TasksManager.Web.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

# Stage 2: Runtime image (ASP.NET Core 11 non-root)
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

# Create writable SQLite data directory owned by built-in non-root user ($APP_UID = 1654)
RUN mkdir -p /app/data && chown -R $APP_UID:$APP_UID /app/data

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .

USER $APP_UID

ENV ASPNETCORE_URLS=http://+:8080 \
    ConnectionStrings__DefaultConnection="Data Source=/app/data/tasksmanager.db"

EXPOSE 8080

ENTRYPOINT ["dotnet", "TasksManager.Web.dll"]
