using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Rems.Core.Access;
using Rems.Core.Messaging;
using Rems.Core.Messaging.Behaviors;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Messaging;

namespace Rems.Core;

public static class CoreRegistration
{
    public static IServiceCollection AddCore(this IServiceCollection services, params Assembly[] moduleAssemblies)
    {
        services.AddSingleton<IClock, SystemClock>();
        services.AddMemoryCache();

        var assemblies = moduleAssemblies
            .Append(typeof(CoreRegistration).Assembly)
            .Distinct()
            .ToArray();

        services.AddDispatcher(assemblies);

        foreach (var assembly in assemblies)
        {
            services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        }

        // Order matters: outer-most first. Logging -> authorization -> validation -> performance.
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(AuthorizationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(PerformanceBehavior<,>));

        return services;
    }
}
