# Этап сборки: используем .NET SDK-образ для восстановления пакетов, сборки и публикации API.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Сначала копируем solution и файл проекта, чтобы Docker мог переиспользовать кэш слоя с `dotnet restore`.
COPY LoadBalancer.sln ./
COPY LoadBalancer/LoadBalancer.csproj LoadBalancer/
RUN dotnet restore LoadBalancer/LoadBalancer.csproj

# Затем копируем остальной исходный код и публикуем приложение в отдельную директорию.
COPY . .
RUN dotnet publish LoadBalancer/LoadBalancer.csproj -c Release -o /app/publish /p:UseAppHost=false

# Этап выполнения: используем более компактный ASP.NET Runtime-образ для запуска опубликованного API.
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Настраиваем HTTP-порт, который будет слушать приложение внутри контейнера.
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

# Копируем опубликованные файлы из этапа сборки и запускаем приложение.
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "LoadBalancer.dll"]
