# Этап сборки
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /app

# Копируем файлы проектов и восстанавливаем зависимости
COPY ["EventTicketing.Presentation/EventTicketing.Presentation.csproj", "EventTicketing.Presentation/"]
COPY ["EventTicketing.Application/EventTicketing.Application.csproj", "EventTicketing.Application/"]
COPY ["EventTicketing.Domain/EventTicketing.Domain.csproj", "EventTicketing.Domain/"]
COPY ["EventTicketing.Infrastructure/EventTicketing.Infrastructure.csproj", "EventTicketing.Infrastructure/"]
RUN dotnet restore "EventTicketing.Presentation/EventTicketing.Presentation.csproj"

# Копируем весь исходный код
COPY . .

# Собираем проект в релизной конфигурации
WORKDIR "/app/EventTicketing.Presentation"
RUN dotnet build "EventTicketing.Presentation.csproj" -c Release -o /app/build

# Публикуем приложение
FROM build AS publish
RUN dotnet publish "EventTicketing.Presentation.csproj" -c Release -o /app/publish

# Финальный образ
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
EXPOSE 80
EXPOSE 443
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "EventTicketing.Presentation.dll"]