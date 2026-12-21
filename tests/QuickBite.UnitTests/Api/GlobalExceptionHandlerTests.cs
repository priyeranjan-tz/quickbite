using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QuickBite.Api.Infrastructure;
using QuickBite.Application.Common;
using QuickBite.Domain.Exceptions;

namespace QuickBite.UnitTests.Api;

public class GlobalExceptionHandlerTests
{
    private sealed class RecordingLogger : ILogger<GlobalExceptionHandler>
    {
        public List<(LogLevel Level, Exception? Exception, string Message)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, exception, formatter(state, exception)));
    }

    private static async Task<(int Status, JsonElement Body, RecordingLogger Logger)> Handle(Exception exception)
    {
        var services = new ServiceCollection().AddProblemDetails().AddLogging().AddCors().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = "POST";
        context.Request.Path = "/api/orders";
        context.Response.Body = new MemoryStream();

        var logger = new RecordingLogger();
        var handler = new GlobalExceptionHandler(
            services.GetRequiredService<IProblemDetailsService>(),
            services.GetRequiredService<Microsoft.AspNetCore.Cors.Infrastructure.ICorsService>(),
            services.GetRequiredService<Microsoft.AspNetCore.Cors.Infrastructure.ICorsPolicyProvider>(),
            logger);

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);
        Assert.True(handled);

        context.Response.Body.Position = 0;
        var body = await JsonDocument.ParseAsync(context.Response.Body);
        return (context.Response.StatusCode, body.RootElement.Clone(), logger);
    }

    [Fact]
    public async Task NotFound_maps_to_404()
    {
        var (status, body, _) = await Handle(new NotFoundException("Order", 5));
        Assert.Equal(404, status);
        Assert.Equal("not_found", body.GetProperty("code").GetString());
        Assert.Contains("Order", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Conflict_maps_to_409_and_keeps_the_reason()
    {
        var (status, body, _) = await Handle(new ConflictException("Order 5 is already Preparing.", "order_not_cancellable"));
        Assert.Equal(409, status);
        Assert.Equal("Order 5 is already Preparing.", body.GetProperty("detail").GetString());
        Assert.Equal("order_not_cancellable", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task BusinessRule_maps_to_422()
    {
        var (status, _, _) = await Handle(new RestaurantClosedException(3, "Spice Route"));
        Assert.Equal(422, status);
    }

    [Fact]
    public async Task Problem_dishes_are_included_in_the_422_body()
    {
        var problems = new[] { new ProblemDish(7, "Mango Lassi", ProblemDishReasons.Unavailable) };

        var (status, body, _) = await Handle(new DishesNotOrderableException(problems));

        Assert.Equal(422, status);
        var dish = Assert.Single(body.GetProperty("problemDishes").EnumerateArray());
        Assert.Equal(7, dish.GetProperty("dishId").GetInt32());
        Assert.Equal("Mango Lassi", dish.GetProperty("name").GetString());
        Assert.Equal("Unavailable", dish.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task Anything_else_is_a_500_that_hides_the_details_and_is_logged_as_an_error()
    {
        var boom = new InvalidOperationException("connection string password=hunter2 leaked");

        var (status, body, logger) = await Handle(boom);

        Assert.Equal(500, status);
        Assert.DoesNotContain("hunter2", body.ToString());
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(boom, entry.Exception);
    }

    [Fact]
    public async Task Expected_domain_errors_are_not_logged_as_errors()
    {
        var (_, _, logger) = await Handle(new ConflictException("nope"));
        Assert.DoesNotContain(logger.Entries, e => e.Level >= LogLevel.Error);
    }
}
