namespace Ramsha.AspNetCore;

/// <summary>
/// Contributes middleware entries to the Ramsha ASP.NET Core application pipeline.
/// </summary>
public interface IRamshaPipelineContributor
{
    /// <summary>Synchronously configures pipeline entries.</summary>
    void Configure(RamshaPipelineContext context)
    {
    }

    /// <summary>Asynchronously configures pipeline entries.</summary>
    Task ConfigureAsync(RamshaPipelineContext context)
    {
        Configure(context);
        return Task.CompletedTask;
    }
}
