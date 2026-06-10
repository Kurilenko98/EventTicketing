# ==========================================
# Этап 1: Среда выполнения (Runtime)
# ==========================================
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
# Декларируем корректные non-root порты
EXPOSE 8080
EXPOSE 8081

# Переключаемся на безопасного встроенного пользователя 'app'
USER app

# ==========================================
# Этап 2: Сборка (SDK)
# ==========================================
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Копируем метаданные проектов для изоляции слоя восстановления зависимостей
COPY ["EventTicketing.Presentation/EventTicketing.Presentation.csproj", "EventTicketing.Presentation/"]
COPY ["EventTicketing.Application/EventTicketing.Application.csproj", "EventTicketing.Application/"]
COPY ["EventTicketing.Domain/EventTicketing.Domain.csproj", "EventTicketing.Domain/"]
COPY ["EventTicketing.Infrastructure/EventTicketing.Infrastructure.csproj", "EventTicketing.Infrastructure/"]

# Изолированный restore
RUN dotnet restore "EventTicketing.Presentation/EventTicketing.Presentation.csproj"

# Копируем исходный код
COPY . .
WORKDIR "/src/EventTicketing.Presentation"

# Сборка без повторного restore
RUN dotnet build "EventTicketing.Presentation.csproj" -c $BUILD_CONFIGURATION -o /app/build --no-restore

# ==========================================
# Этап 3: Публикация артефактов
# ==========================================
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
# Флаг UseAppHost=false отключает генерацию native-бинарника под конкретную ОС, оставляя кроссплатформенный DLL
RUN dotnet publish "EventTicketing.Presentation.csproj" -c $BUILD_CONFIGURATION -o /app/publish --no-restore /p:UseAppHost=false

# ==========================================
# Этап 4: Финальный минимальный образ
# ==========================================
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "EventTicketing.Presentation.dll"]