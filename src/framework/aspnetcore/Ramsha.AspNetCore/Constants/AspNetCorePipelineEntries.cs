namespace Ramsha.AspNetCore;

/// <summary>
/// Standard entry names used by <see cref="AspNetCorePipelineContributor"/> when building the HTTP pipeline.
/// </summary>
public static class AspNetCorePipelineEntries
{
    /// <summary>Prefix shared by all built-in ASP.NET Core pipeline entries.</summary>
    public const string Prefix = "aspnetcore_";

    /// <summary>Global exception handler middleware entry.</summary>
    public const string ExceptionHandler = Prefix + "exception-handler";

    /// <summary>Request localization middleware entry.</summary>
    public const string Localization = Prefix + "localization";

    /// <summary>Authentication middleware entry.</summary>
    public const string Authentication = Prefix + "authentication";

    /// <summary>Authorization middleware entry.</summary>
    public const string Authorization = Prefix + "authorization";

    /// <summary>Endpoint routing middleware entry.</summary>
    public const string Routing = Prefix + "routing";

    /// <summary>Endpoint execution middleware entry.</summary>
    public const string Endpoints = Prefix + "endpoints";

    /// <summary>Static files middleware entry.</summary>
    public const string StaticFiles = Prefix + "static-files";

    /// <summary>HTTPS redirection middleware entry.</summary>
    public const string HttpsRedirection = Prefix + "https-redirection";

    /// <summary>Request unit-of-work middleware entry.</summary>
    public const string UnitOfWork = Prefix + "uow";
}
