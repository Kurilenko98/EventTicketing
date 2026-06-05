using NetArchTest.Rules;
using System.Reflection;

namespace EventTicketing.ArchitectureTests;

public class ArchitectureTests
{
    private const string DomainNamespace = "EventTicketing.Domain";
    private const string ApplicationNamespace = "EventTicketing.Application";
    private const string InfrastructureNamespace = "EventTicketing.Infrastructure";

    private static readonly Assembly ApplicationAssembly = typeof(Application.DependencyInjection).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(Infrastructure.DependencyInjection).Assembly;

    // Сборки, в которых могут быть объявлены обработчики MediatR
    private static readonly List<Assembly> HandlerAssemblies = [ApplicationAssembly, InfrastructureAssembly];

    [Fact]
    public void Domain_Should_Not_Reference_Any_Infrastructure_Or_Application()
    {
        var result = Types.InAssembly(typeof(Domain.Entities.Event).Assembly)
            .That()
            .ResideInNamespace(DomainNamespace)
            .ShouldNot()
            .HaveDependencyOn(ApplicationNamespace)
            .And()
            .HaveDependencyOn(InfrastructureNamespace)
            .GetResult();

        AssertResult(result, "Ядро домена (Domain) не должно иметь зависимостей от слоев Application или Infrastructure.");
    }

    [Fact]
    public void Domain_Should_Not_Reference_EntityFrameworkCore()
    {
        var result = Types.InAssembly(typeof(Domain.Entities.Event).Assembly)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        AssertResult(result, "Доменный слой не должен зависеть от ORM (EntityFrameworkCore).");
    }

    [Fact]
    public void Domain_Should_Not_Reference_AspNetCore_Identity()
    {
        var result = Types.InAssembly(typeof(Domain.Entities.Event).Assembly)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.AspNetCore.Identity")
            .GetResult();

        AssertResult(result, "Доменный слой не должен зависеть от инфраструктуры аутентификации (AspNetCore.Identity).");
    }

    [Fact]
    public void Application_Should_Not_Reference_Infrastructure()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .That()
            .ResideInNamespace(ApplicationNamespace)
            .ShouldNot()
            .HaveDependencyOn(InfrastructureNamespace)
            .GetResult();

        AssertResult(result, "Слой бизнес-логики (Application) не должен зависеть от реализации (Infrastructure).");
    }

    [Fact]
    public void Application_Should_Not_Reference_Npgsql()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOn("Npgsql")
            .GetResult();

        AssertResult(result, "Слой Application не должен напрямую использовать драйвер базы данных Npgsql.");
    }

    [Fact]
    public void Handlers_Should_Be_Named_Handler()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .That()
            .ImplementInterface(typeof(MediatR.IRequestHandler<,>))
            .Should()
            .HaveNameEndingWith("Handler")
            .GetResult();

        AssertResult(result, "Все обработчики запросов MediatR обязаны иметь суффикс 'Handler' в названии.");
    }

    [Fact]
    public void Validators_Should_Be_Named_Validator()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .That()
            .ImplementInterface(typeof(FluentValidation.IValidator<>))
            .Should()
            .HaveNameEndingWith("Validator")
            .GetResult();

        AssertResult(result, "Все валидаторы FluentValidation обязаны иметь суффикс 'Validator' в названии.");
    }

    [Fact]
    public void Controllers_Should_Be_Named_Controller()
    {
        var result = Types.InAssembly(typeof(Presentation.Controllers.EventsController).Assembly)
            .That()
            .Inherit(typeof(Microsoft.AspNetCore.Mvc.ControllerBase))
            .Should()
            .HaveNameEndingWith("Controller")
            .GetResult();

        AssertResult(result, "Все API-контроллеры обязаны наследоваться от ControllerBase и иметь суффикс 'Controller'.");
    }

    [Fact]
    public void Domain_Should_Not_Contain_Infrastructure_Models()
    {
        var domainTypes = typeof(Domain.Entities.Event).Assembly.GetTypes()
            .Where(t => t.Namespace?.StartsWith("EventTicketing.Domain") == true);

        var forbiddenNames = new HashSet<string>
        {
            "OutboxMessage", "InboxMessage", "OutboxStatus",
            "IdempotentRequest", "EventTypeRegistry"
        };

        var found = domainTypes.Where(t => forbiddenNames.Contains(t.Name)).ToList();
        Assert.Empty(found);
    }

    [Fact]
    public void Domain_Should_Not_Reference_Cryptography()
    {
        var result = Types.InAssembly(typeof(Domain.Entities.Event).Assembly)
            .ShouldNot()
            .HaveDependencyOn("System.Security.Cryptography")
            .GetResult();

        Assert.True(result.IsSuccessful,
            "Domain layer must not depend on cryptographic primitives.");
    }

    // ------- Новые/исправленные тесты (Этап 2.5) -------

    [Fact]
    public void DomainEventHandlers_MustNot_DependOnHttpClients_AcrossAllLayers()
    {
        foreach (var assembly in HandlerAssemblies)
        {
            var result = Types.InAssembly(assembly)
                .That()
                .ImplementInterface(typeof(MediatR.INotificationHandler<>))
                .ShouldNot()
                .HaveDependencyOnAny("System.Net.Http", "Microsoft.Extensions.Http")
                .GetResult();

            AssertResult(result, $"В сборке [{assembly.GetName().Name}] обработчики доменных событий выполняются внутри транзакции БД и не должны иметь прямых зависимостей от HTTP-клиентов.");
        }
    }

    [Fact]
    public void DomainEventHandlers_MustNot_BeInExternalServicesNamespace()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .That()
            .ImplementInterface(typeof(MediatR.INotificationHandler<>))
            .ShouldNot()
            .ResideInNamespace("EventTicketing.Infrastructure.ExternalServices")
            .GetResult();

        AssertResult(result, "Обработчики доменных событий не должны находиться в пространстве имён ExternalServices. Интеграции должны осуществляться изолированно.");
    }

    private static void AssertResult(TestResult result, string errorMessagePrefix)
    {
        if (!result.IsSuccessful)
        {
            var failingTypes = result.FailingTypeNames != null
                ? string.Join(", ", result.FailingTypeNames)
                : "Нет данных о типах";

            Assert.True(result.IsSuccessful, $"{errorMessagePrefix} Нарушившие типы: [{failingTypes}]");
        }
    }
}