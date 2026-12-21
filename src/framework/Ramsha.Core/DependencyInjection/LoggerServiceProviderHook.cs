using Microsoft.Extensions.Logging;

namespace Ramsha;

/// <summary>
/// Diagnostic <see cref="IServiceProviderHook"/> that logs resolved service types at debug level.
/// </summary>
public sealed class LoggerServiceProviderHook : IServiceProviderHook
{
    private readonly ILogger<LoggerServiceProviderHook> _logger;

    /// <summary>Initializes a new instance of <see cref="LoggerServiceProviderHook"/>.</summary>
    public LoggerServiceProviderHook(ILogger<LoggerServiceProviderHook> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public void ServiceResolved(Type serviceType, object service)
    {
        _logger.LogDebug($"ServiceResolved: serviceType = {serviceType}, service = {service}");
    }
}
