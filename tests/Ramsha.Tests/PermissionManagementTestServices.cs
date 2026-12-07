using Microsoft.Extensions.DependencyInjection;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Tests;

// Explicit test-only authorization bypass for catalog projection unit tests.
internal static class PermissionManagementTestServices
{
    public static IServiceCollection AllowPermissionManagementForTests(this IServiceCollection services)
        => services.AddSingleton<IPermissionManagementAuthorizer>(new Allow());

    private sealed class Allow : IPermissionManagementAuthorizer
    {
        public Task AuthorizeAsync(PermissionManagementResource resource, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
