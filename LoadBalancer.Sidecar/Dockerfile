# Этап сборки: используем .NET SDK-образ для восстановления пакетов, сборки и публикации sidecar-воркера.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Сначала копируем solution и файлы проектов, чтобы слой с NuGet restore хорошо кэшировался.
COPY LoadBalancer.sln ./
COPY LoadBalancer/LoadBalancer.csproj LoadBalancer/
COPY LoadBalancer.Sidecar/LoadBalancer.Sidecar.csproj LoadBalancer.Sidecar/
RUN dotnet restore LoadBalancer.Sidecar/LoadBalancer.Sidecar.csproj

# Затем копируем весь репозиторий и публикуем sidecar в выходную директорию.
COPY . .
RUN dotnet publish LoadBalancer.Sidecar/LoadBalancer.Sidecar.csproj -c Release -o /app/publish /p:UseAppHost=false

# Этап выполнения: используем более легковесный .NET Runtime-образ, так как sidecar не является ASP.NET-приложением.
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Копируем опубликованные файлы из этапа сборки и запускаем фоновый воркер.
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "LoadBalancer.Sidecar.dll"]
