using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuickBite.Application.Abstractions;
using QuickBite.Domain.Common;

namespace QuickBite.Infrastructure.Persistence;

/// <summary>
/// Runs every <see cref="IDomainEventHandler{TEvent}"/> registered for an event. By the time it runs the business
/// change is already committed, so a failing handler (say, a notification) is logged and must not turn a
/// successful request into an error.
/// </summary>
internal sealed class DomainEventDispatcher(IServiceProvider services, ILogger<DomainEventDispatcher> logger)
    : IDomainEventDispatcher
{
    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        foreach (var domainEvent in domainEvents)
        {
            var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType());
            var handle = handlerType.GetMethod(nameof(IDomainEventHandler<IDomainEvent>.HandleAsync))!;

            foreach (var handler in services.GetServices(handlerType))
            {
                try
                {
                    await (Task)handle.Invoke(handler, [domainEvent, cancellationToken])!;
                }
                catch (Exception ex)
                {
                    var failure = ex is TargetInvocationException { InnerException: { } inner } ? inner : ex;
                    logger.LogError(failure, "Handler {Handler} failed for domain event {DomainEvent}",
                        handler!.GetType().Name, domainEvent.GetType().Name);
                }
            }
        }
    }
}
