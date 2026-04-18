---

```markdown
# Event Ticketing API

Modern backend for an event ticketing system, built using Clean Architecture, CQRS, and modern .NET technologies.

---

## 🎯 Project Goals

- Demonstrate the ability to build scalable and reliable .NET 9 applications.
- Implement complex business logic with protection against concurrent access (overselling).
- Apply modern patterns: CQRS (MediatR), Outbox Pattern, background jobs, caching.
- Provide full test coverage (unit + integration with Testcontainers).

---

## 🏗 Architecture

The project follows **Clean Architecture** principles with clear separation of concerns:

```

EventTicketing.sln
├── Domain          # Entities, aggregates, domain events, exceptions
├── Application     # Commands, queries, handlers, interfaces, DTOs
├── Infrastructure  # EF Core + PostgreSQL, Redis, Hangfire, Outbox
├── Presentation    # ASP.NET Core Web API, Middleware, Swagger
└── tests
├── UnitTests
└── IntegrationTests

````

---

## 🔧 Tech Stack

| Component        | Technology                                      |
|-----------------|--------------------------------------------------|
| .NET            | .NET 9                                           |
| API             | ASP.NET Core Web API                             |
| Database        | PostgreSQL 15 + Entity Framework Core 9          |
| Caching         | Redis 7 (StackExchange.Redis)                    |
| Background Jobs | Hangfire + PostgreSQL                            |
| Validation      | FluentValidation                                 |
| Auth            | JWT + ASP.NET Core Identity                      |
| Resilience      | Polly (Retry, Circuit Breaker)                   |
| Logging         | Serilog                                          |
| Testing         | xUnit, Moq, Testcontainers, Respawn, FluentAssertions |
| Containers      | Docker, Docker Compose                           |

---

## 🚀 Getting Started

### Prerequisites

- .NET 9 SDK
- Docker & Docker Compose

### Run with Docker Compose

```bash
git clone <repo-url>
cd EventTicketing
docker-compose up -d
````

API will be available at:

```
http://localhost:5000/swagger
```

---

## 📚 API Documentation

Swagger UI is available at `/swagger`.

### Main Endpoints

* **Auth**

  * `POST /api/auth/register`
  * `POST /api/auth/login`

* **Events**

  * `GET /api/events`
  * `GET /api/events/{id}`
  * `POST /api/events`
  * `PUT /api/events/{id}`
  * `DELETE /api/events/{id}`

* **Bookings**

  * `POST /api/bookings`
  * `POST /api/bookings/{id}/confirm`
  * `POST /api/bookings/{id}/cancel`
  * `GET /api/bookings`

---

## 🧪 Testing

```bash
dotnet test
```

Integration tests use Testcontainers (PostgreSQL + Redis).

---

## ⚙️ Implementation Highlights

### Overselling Protection

Uses **optimistic concurrency** (`xmin` in PostgreSQL).
Polly retries failed operations automatically.

### Outbox Pattern

Currently implemented as a placeholder (marks messages as processed).
Future improvements: email, notifications.

### Background Jobs

* Booking expiration cleanup
* Outbox processing

---

## 📌 Environment Variables

| Variable                             | Description           |
| ------------------------------------ | --------------------- |
| ConnectionStrings__DefaultConnection | PostgreSQL connection |
| ConnectionStrings__Redis             | Redis connection      |
| Jwt__Key                             | JWT secret            |
| Jwt__Issuer                          | Token issuer          |
| Jwt__Audience                        | Token audience        |
| Jwt__ExpireMinutes                   | Token lifetime        |

---

## 🐞 Known Limitations

* Redis KEYS used for cache invalidation (not production-safe)
* Outbox processor is simplified

---

## 📄 License

Educational / portfolio project.

---

# 🇷🇺 Русская версия

Современный backend для системы бронирования билетов на мероприятия, реализованный с использованием Clean Architecture, CQRS и современных технологий .NET.

---

## 🎯 Цели проекта

* Демонстрация навыков разработки масштабируемых .NET-приложений.
* Реализация сложной бизнес-логики с защитой от overselling.
* Применение современных подходов: CQRS, Outbox Pattern, кэширование.
* Полное покрытие тестами (unit + integration).

---

## 🏗 Архитектура

Проект построен по принципам **Clean Architecture**:

```
Domain / Application / Infrastructure / Presentation
```

---

## 🔧 Технологический стек

* .NET 9
* ASP.NET Core Web API
* PostgreSQL + EF Core
* Redis
* Hangfire
* FluentValidation
* JWT
* Polly
* Serilog
* xUnit + Testcontainers

---

## 🚀 Быстрый старт

```bash
git clone <repo-url>
cd EventTicketing
docker-compose up -d
```

Swagger:

```
http://localhost:5000/swagger
```

---

## 📚 API

Основные эндпоинты:

* Аутентификация
* Мероприятия
* Бронирования

---

## 🧪 Тестирование

```bash
dotnet test
```

---

## ⚙️ Особенности

### Защита от overselling

Оптимистическая блокировка (`xmin`).

### Outbox Pattern

В текущей версии — заглушка.

### Фоновые задачи

* Очистка просроченных броней
* Обработка Outbox

---

## 🐞 Ограничения

* KEYS в Redis (не для production)
* Упрощённый Outbox

---

## 📄 Лицензия

Учебный / портфельный проект.