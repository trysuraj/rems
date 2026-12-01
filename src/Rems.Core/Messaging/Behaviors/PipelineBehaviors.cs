using System.Diagnostics;
using FluentValidation;
using Microsoft.Extensions.Logging;
using Rems.Core.Access;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Exceptions;
using Rems.SharedKernel.Messaging;

namespace Rems.Core.Messaging.Behaviors;

internal sealed class LoggingBehavior<TRequest, TResponse>(
    ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        logger.LogDebug("Handling {Request}", typeof(TRequest).Name);
        var response = await next();
        logger.LogDebug("Handled {Request}", typeof(TRequest).Name);
        return response;
    }
}

internal sealed class ValidationBehavior<TRequest, TResponse>(
    IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (!validators.Any()) return await next();

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(validators.Select(v => v.ValidateAsync(context, cancellationToken)));
        var failures = results.SelectMany(r => r.Errors).Where(f => f is not null).ToArray();

        if (failures.Length == 0) return await next();

        var errors = failures
            .GroupBy(f => string.IsNullOrWhiteSpace(f.PropertyName) ? "_" : f.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).ToArray());

        throw new RequestValidationException(errors);
    }
}

internal sealed class AuthorizationBehavior<TRequest, TResponse>(
    ICurrentUser currentUser,
    IAccessService accessService)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not ISecuredRequest secured) return await next();

        if (!currentUser.IsAuthenticated || currentUser.UserId is null)
            throw new UnauthorizedException();

        var userId = currentUser.UserId.Value;

        if (secured.RequiredModule is { Length: > 0 } module &&
            !await accessService.HasModuleAsync(userId, module, cancellationToken))
        {
            throw new ForbiddenException($"Module '{module}' is not assigned to this user.");
        }

        if (secured.RequiredPermission is { Length: > 0 } permission &&
            !await accessService.HasPermissionAsync(userId, permission, cancellationToken))
        {
            throw new ForbiddenException($"Permission '{permission}' is required.");
        }

        return await next();
    }
}

internal sealed class PerformanceBehavior<TRequest, TResponse>(
    ILogger<PerformanceBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    private const int ThresholdMs = 400;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await next();
        stopwatch.Stop();

        if (stopwatch.ElapsedMilliseconds > ThresholdMs)
        {
            logger.LogWarning("Slow request {Request} took {Elapsed}ms", typeof(TRequest).Name, stopwatch.ElapsedMilliseconds);
        }

        return response;
    }
}
