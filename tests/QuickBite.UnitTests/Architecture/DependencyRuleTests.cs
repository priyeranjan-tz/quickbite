using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using QuickBite.Api.Infrastructure;
using QuickBite.Application.Orders;
using QuickBite.Domain.Common;
using QuickBite.Domain.Orders;
using QuickBite.Infrastructure.Persistence;

namespace QuickBite.UnitTests.Architecture;

/// <summary>
/// Class 9, "the dependency rule": source code dependencies point inward only.
/// <code>Api -> Infrastructure -> Application -> Domain</code>, and Domain knows nothing about anything.
/// These tests fail the build the day someone adds a forbidden reference, instead of a reviewer having to notice.
/// </summary>
public class DependencyRuleTests
{
    private static readonly Assembly Domain = typeof(Order).Assembly;
    private static readonly Assembly Application = typeof(PlaceOrderHandler).Assembly;
    private static readonly Assembly Infrastructure = typeof(QuickBiteDbContext).Assembly;
    private static readonly Assembly Api = typeof(GlobalExceptionHandler).Assembly;

    private static IReadOnlyList<string> References(Assembly assembly)
        => assembly.GetReferencedAssemblies().Select(a => a.Name!).OrderBy(n => n).ToList();

    private static void AssertNoReferenceTo(Assembly assembly, params string[] forbiddenPrefixes)
    {
        var offending = References(assembly)
            .Where(name => forbiddenPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
            .ToList();

        Assert.True(offending.Count == 0,
            $"{assembly.GetName().Name} must not reference: {string.Join(", ", offending)}");
    }

    // ---- Domain: the centre. Pure C#.
    [Fact]
    public void Domain_references_no_other_QuickBite_project()
        => AssertNoReferenceTo(Domain, "QuickBite.");

    [Fact]
    public void Domain_references_no_framework_or_database_library()
        => AssertNoReferenceTo(Domain,
            "Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore", "Microsoft.Extensions", "System.ComponentModel.Annotations",
            "System.Text.Json", "Newtonsoft");

    // ---- Application: use cases. Knows the Domain, and only talks to the outside through ports.
    [Fact]
    public void Application_references_neither_Infrastructure_nor_Api()
        => AssertNoReferenceTo(Application, "QuickBite.Infrastructure", "QuickBite.Api");

    [Fact]
    public void Application_references_no_database_or_web_library()
        => AssertNoReferenceTo(Application, "Microsoft.EntityFrameworkCore", "Npgsql", "Microsoft.AspNetCore");

    // ---- Infrastructure: adapters. Implements ports; nothing may depend on it, and it never reaches for the web layer.
    [Fact]
    public void Infrastructure_does_not_reference_Api()
        => AssertNoReferenceTo(Infrastructure, "QuickBite.Api");

    [Fact]
    public void Nothing_inside_the_core_references_Infrastructure()
    {
        AssertNoReferenceTo(Domain, "QuickBite.Infrastructure");
        AssertNoReferenceTo(Application, "QuickBite.Infrastructure");
    }

    // ---- Api: the composition root. Controllers are thin and see use cases only.
    private static IEnumerable<Type> Controllers
        => Api.GetTypes().Where(t => t.IsClass && !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t));

    [Fact]
    public void There_are_controllers_to_check()
        => Assert.NotEmpty(Controllers);

    [Fact]
    public void Controllers_depend_only_on_use_case_handlers()
    {
        foreach (var controller in Controllers)
            foreach (var parameter in controller.GetConstructors().Single().GetParameters())
            {
                var type = parameter.ParameterType;
                Assert.True(type.Assembly == Application && type.Name.EndsWith("Handler", StringComparison.Ordinal),
                    $"{controller.Name} takes {type.Name}; controllers may depend only on Application *Handler classes " +
                    "(not DbContext, repositories, queries or services).");
            }
    }

    // ---- Handlers depend on abstractions, never on concrete infrastructure.
    [Fact]
    public void Handlers_depend_only_on_interfaces_and_the_clock()
    {
        var handlers = Application.GetTypes().Where(t => t.IsClass && !t.IsAbstract && t.Name.EndsWith("Handler", StringComparison.Ordinal)
                                                         && !t.GetInterfaces().Any(IsDomainEventHandlerInterface));
        Assert.NotEmpty(handlers);

        foreach (var handler in handlers)
            foreach (var parameter in handler.GetConstructors().Single().GetParameters())
            {
                var type = parameter.ParameterType;
                Assert.True(type.IsInterface || type == typeof(TimeProvider) || (type.IsGenericType && type.Name.StartsWith("IOptions")),
                    $"{handler.Name} takes concrete type {type.Name}; handlers must depend on ports (interfaces).");
            }
    }

    private static bool IsDomainEventHandlerInterface(Type t)
        => t.IsGenericType && t.GetGenericTypeDefinition().Name.StartsWith("IDomainEventHandler", StringComparison.Ordinal);
}

/// <summary>Class 9, "what goes where": the shape of the domain model itself.</summary>
public class DomainModelRuleTests
{
    private static readonly Assembly Domain = typeof(Order).Assembly;

    private static IEnumerable<Type> ConcreteTypes(Func<Type, bool> predicate)
        => Domain.GetTypes().Where(t => t.IsClass && !t.IsAbstract && predicate(t));

    private static bool DerivesFromEntity(Type t)
    {
        for (var current = t.BaseType; current is not null; current = current.BaseType)
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(Entity<>))
                return true;
        return false;
    }

    private static IEnumerable<Type> Entities => ConcreteTypes(DerivesFromEntity);
    private static IEnumerable<Type> AggregateRoots => ConcreteTypes(t => typeof(IAggregateRoot).IsAssignableFrom(t));

    [Fact]
    public void The_model_has_the_aggregates_we_expect()
        => Assert.Equal(new[] { "Customer", "Dish", "Order", "Restaurant" }, AggregateRoots.Select(t => t.Name).OrderBy(n => n));

    [Fact]
    public void Entities_have_no_public_setters_so_every_change_goes_through_a_method_that_checks_the_rules()
    {
        foreach (var entity in Entities)
            foreach (var property in entity.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                Assert.False(property.SetMethod is { IsPublic: true },
                    $"{entity.Name}.{property.Name} has a public setter; change state through a behaviour method instead.");
    }

    [Fact]
    public void Entities_expose_no_mutable_collections()
    {
        var mutable = new[] { typeof(ICollection<>), typeof(IList<>), typeof(List<>), typeof(ISet<>), typeof(HashSet<>), typeof(IDictionary<,>) };

        foreach (var entity in Entities)
            foreach (var property in entity.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var type = property.PropertyType;
                var offending = type.IsGenericType && mutable.Contains(type.GetGenericTypeDefinition());
                Assert.False(offending, $"{entity.Name}.{property.Name} exposes a mutable {type.Name}; expose IReadOnlyCollection<T> instead.");
            }
    }

    [Fact]
    public void Entities_have_no_public_constructors_so_they_can_only_be_created_through_their_factory_methods()
    {
        foreach (var entity in Entities)
            Assert.Empty(entity.GetConstructors(BindingFlags.Public | BindingFlags.Instance));
    }

    [Fact]
    public void Aggregates_refer_to_other_aggregates_by_id_not_by_object()
    {
        var roots = AggregateRoots.ToHashSet();

        foreach (var entity in Entities)
            foreach (var property in entity.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var element = property.PropertyType.IsGenericType ? property.PropertyType.GetGenericArguments()[0] : property.PropertyType;
                Assert.False(roots.Contains(element) && element != entity,
                    $"{entity.Name}.{property.Name} holds a {element.Name} object; refer to another aggregate by its id.");
            }
    }

    [Fact]
    public void Value_objects_are_immutable_records()
    {
        foreach (var valueObject in new[] { typeof(QuickBite.Domain.SharedKernel.Money), typeof(QuickBite.Domain.SharedKernel.Email), typeof(QuickBite.Domain.SharedKernel.Quantity) })
        {
            Assert.True(valueObject.IsSealed, $"{valueObject.Name} should be sealed.");
            Assert.NotNull(valueObject.GetMethod("<Clone>$"));   // compiler-generated: it is a record, so equality is by value
            foreach (var property in valueObject.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                Assert.True(property.SetMethod is null || !property.SetMethod.IsPublic || IsInitOnly(property),
                    $"{valueObject.Name}.{property.Name} must not be settable after construction.");
        }
    }

    private static bool IsInitOnly(PropertyInfo property)
        => property.SetMethod!.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.FullName == "System.Runtime.CompilerServices.IsExternalInit");

    // ---- Repositories: one per aggregate root, in the Domain, in business words.
    private static IEnumerable<Type> RepositoryPorts => Domain.GetTypes().Where(t => t.IsInterface && t.Name.EndsWith("Repository", StringComparison.Ordinal));

    [Fact]
    public void Every_aggregate_root_has_exactly_one_repository_port_in_the_domain()
    {
        foreach (var root in AggregateRoots)
            Assert.Single(RepositoryPorts, port => port.Name == $"I{root.Name}Repository");
    }

    [Fact]
    public void Only_aggregate_roots_have_repositories()
    {
        var roots = AggregateRoots.Select(t => $"I{t.Name}Repository").ToHashSet();

        foreach (var port in RepositoryPorts)
            Assert.True(roots.Contains(port.Name), $"{port.Name} is for something that is not an aggregate root (e.g. OrderItem is reached through Order).");
    }

    [Fact]
    public void Repositories_have_no_Update_or_Delete_and_are_not_generic()
    {
        foreach (var port in RepositoryPorts)
        {
            Assert.False(port.IsGenericType, $"{port.Name} should be specific to its aggregate, not a generic IRepository<T>.");
            Assert.DoesNotContain(port.GetMethods(), m => m.Name.StartsWith("Update", StringComparison.Ordinal) || m.Name.StartsWith("Delete", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Repositories_do_not_leak_IQueryable()
    {
        foreach (var port in RepositoryPorts)
            foreach (var method in port.GetMethods())
                Assert.False(method.ReturnType.IsGenericType && method.ReturnType.GetGenericArguments().Any(a => a.Name.StartsWith("IQueryable")) || method.ReturnType.Name.StartsWith("IQueryable"),
                    $"{port.Name}.{method.Name} returns IQueryable; that would let callers write database queries.");
    }

    // ---- Domain events: immutable facts, named in the past tense.
    [Fact]
    public void Domain_events_are_sealed_records_named_in_the_past_tense()
    {
        var events = ConcreteTypes(t => typeof(IDomainEvent).IsAssignableFrom(t)).ToList();
        Assert.NotEmpty(events);

        foreach (var domainEvent in events)
        {
            Assert.True(domainEvent.IsSealed, $"{domainEvent.Name} should be sealed.");
            Assert.NotNull(domainEvent.GetMethod("<Clone>$"));
            Assert.True(domainEvent.Name.EndsWith("ed", StringComparison.Ordinal), $"{domainEvent.Name} should be named in the past tense (it already happened).");
        }
    }
}
