using Microsoft.AspNetCore.Builder;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.AspNetCore;

/// <summary>
/// Registers the default ordered ASP.NET Core middleware entries on the Ramsha pipeline.
/// </summary>
public class AspNetCorePipelineContributor : IRamshaPipelineContributor
{
    /// <inheritdoc />
    public void Configure(RamshaPipelineContext context)
    {
        var aspNetCoreOptions = context.GetOptions<AspNetCoreOptions>().Value;

        var entryOptions = new RamshaPipelineEntryOptions
        {
            CanMove = false,
            CanRemove = false
        };

        context.Pipeline.Use(AspNetCorePipelineEntries.Localization, app =>
        {
            app.UseRamshaRequestLocalization();
        });

        context.Pipeline.Use(AspNetCorePipelineEntries.ExceptionHandler, app =>
        {
            app.UseExceptionHandler();
        }, entryOptions, () => aspNetCoreOptions.ExceptionHandler);

        context.Pipeline.Use(AspNetCorePipelineEntries.HttpsRedirection, app =>
        {
            app.UseHttpsRedirection();
        }, entryOptions, () => aspNetCoreOptions.HttpsRedirection);

        context.Pipeline.Use(AspNetCorePipelineEntries.StaticFiles, app =>
        {
            app.UseStaticFiles();
        }, entryOptions);

        // Routing selects endpoint transaction metadata but performs no application
        // database access. Initialize the request before authentication and organization.
        context.Pipeline.Use(AspNetCorePipelineEntries.Routing, app =>
        {
            app.UseRouting();
        }, entryOptions);

        var unitOfWorkOptions = context.GetOptions<GlobalUnitOfWorkOptions>().Value;

        context.Pipeline.Use(AspNetCorePipelineEntries.UnitOfWork, app =>
        {
            app.UseUnitOfWork();
        }, entryOptions, () => unitOfWorkOptions.IsEnabled);

        context.Pipeline.Use(AspNetCorePipelineEntries.Authentication, app =>
        {
            app.UseAuthentication();
        }, entryOptions);

        context.Pipeline.Use(AspNetCorePipelineEntries.Authorization, app =>
        {
            app.UseAuthorization();
        }, entryOptions);

        context.Pipeline.Use(AspNetCorePipelineEntries.Endpoints, app =>
        {
            app.UseRamshaEndpoints();
        }, entryOptions);
    }
}
