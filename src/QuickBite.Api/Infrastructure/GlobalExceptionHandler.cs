using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using QuickBite.Application.Common;
using QuickBite.Domain.Exceptions;

namespace QuickBite.Api.Infrastructure;

/// <summary>
/// The one place exceptions become HTTP responses, so controllers contain no try/catch.
/// NotFound -> 404, Conflict -> 409, BusinessRule -> 422, everything else -> 500.
/// (400s never reach here: [ApiController] model validation answers those before the action runs.)
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ICorsService corsService,
    ICorsPolicyProvider corsPolicyProvider,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            NotFoundException e => Create(StatusCodes.Status404NotFound, "Not found", e),
            ConflictException e => Create(StatusCodes.Status409Conflict, "Conflict", e),
            BusinessRuleException e => Create(StatusCodes.Status422UnprocessableEntity, "Business rule violated", e),
            _ => new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred",
                // Never leak exception details to clients.
                Detail = "Something went wrong on our side. Please try again later."
            }
        };

        if (exception is DomainException)
        {
            logger.LogInformation("Request {Method} {Path} rejected with {StatusCode}: {Reason}",
                httpContext.Request.Method, httpContext.Request.Path, problem.Status, exception.Message);
        }
        else
        {
            logger.LogError(exception, "Unexpected error while handling {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;

        // The exception-handler middleware clears the response headers (including the ones UseCors added),
        // and a browser cannot read an error response that has no CORS headers - so put them back.
        var corsPolicy = await corsPolicyProvider.GetPolicyAsync(httpContext, policyName: null);
        if (corsPolicy is not null)
            corsService.ApplyResult(corsService.EvaluatePolicy(httpContext, corsPolicy), httpContext.Response);

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    private static ProblemDetails Create(int status, string title, DomainException exception)
    {
        var problem = new ProblemDetails { Status = status, Title = title, Detail = exception.Message };
        problem.Extensions["code"] = exception.Code;
        foreach (var (key, value) in exception.Extensions)
            problem.Extensions[key] = value;
        return problem;
    }
}

