using GameSharp.Collections;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace GameSharp.Engine;

public static class Extensions
{
    /// <summary>
    /// Gets a typed logger instance for the specified type from the provided read-only type lookup for services.
    /// </summary>
    /// <typeparam name="T">The type for which to create the logger.</typeparam>
    /// <param name="services">The read-only type lookup for services.</param>
    /// <returns>A typed logger instance.</returns>
    public static ILogger GetTypedLogger<T>(this IReadOnlyTypeLookup services)
    {
        return services.TryGetOne(out ILoggerFactory? factory) ? factory.CreateLogger<T>() : NullLogger.Instance;
    }
}
