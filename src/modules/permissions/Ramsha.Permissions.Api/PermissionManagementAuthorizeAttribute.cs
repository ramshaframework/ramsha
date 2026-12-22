using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.AspNetCore;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Api;

/// <summary>
/// Endpoint permission gate using the same target-aware authorizer as non-HTTP calls.
/// Unlike a static policy name, this honors configured permission roots and evaluates
/// the editor's target scope, not the caller's current company/branch headers.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PermissionManagementAuthorizeAttribute(PermissionManagementOperation operation) : Attribute, IAsyncActionFilter
{
    /// <summary>Gets the permission management operation required by the decorated action.</summary>
    public PermissionManagementOperation Operation { get; } = operation;

    /// <inheritdoc />
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.User.Identities.All(i => !i.IsAuthenticated))
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        var authorizer = context.HttpContext.RequestServices.GetService<IPermissionManagementAuthorizer>();
        if (authorizer is null)
        {
            context.Result = new StatusCodeResult(403);
            return;
        }

        var args = context.ActionArguments;
        object? Arg(string name) => args.TryGetValue(name, out var value) ? value : null;
        var request = args.Values.OfType<UpdatePermissionsRequest>().FirstOrDefault();
        var providerName = request?.ProviderName ?? Arg("providerName") as string;
        var providerKey = request?.ProviderKey ?? Arg("providerKey") as string;
        IReadOnlyList<PermissionInput>? changes = request?.Permissions;
        if (changes is null && Operation == PermissionManagementOperation.UpdateAssignments
            && Arg("permissionName") is string name)
        {
            changes = [new(name, !HttpMethods.IsDelete(context.HttpContext.Request.Method))];
        }

        try
        {
            await authorizer.AuthorizeAsync(new(Operation, providerName, providerKey, changes), context.HttpContext.RequestAborted);
        }
        catch (RamshaErrorException error) when ((int)error.Status is >= 400 and < 500)
        {
            var result = error.ToResult().LocalizeForResponse(context.HttpContext);
            if (Operation == PermissionManagementOperation.UpdateAssignments &&
                context.HttpContext.RequestServices.GetService<IPermissionAuditWriter>() is { } audit)
            {
                var method = context.HttpContext.Request.Method;
                var auditOperation = HttpMethods.IsPut(method)
                    ? "Permission.UpdateBatch"
                    : HttpMethods.IsDelete(method) ? "Permission.Revoke" : "Permission.Assign";
                // The action/decorator is never reached on rejection. Record exactly this
                // failed attempt without using the possibly-spoofed active scope headers.
                await audit.RecordAsync(
                    PermissionAuditEntry.FromTarget(
                        auditOperation,
                        providerName,
                        providerKey,
                        changes?.Select(c => new { c.Name, c.IsEnabled }).ToArray(),
                        false,
                        result.Code,
                        result.Message),
                    CancellationToken.None);
            }

            context.Result = new ObjectResult(result) { StatusCode = result.GetHttpStatusCode() };
            return;
        }

        await next();
    }
}
