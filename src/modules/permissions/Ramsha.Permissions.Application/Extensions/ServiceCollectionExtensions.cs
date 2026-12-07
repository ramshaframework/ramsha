using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPermissionsApplicationServices(this IServiceCollection services)
    {
        services.AddRamshaService<IPermissionsService, PermissionsService>();
        services.TryAddTransient<IPermissionManagementAuthorizer, PermissionManagementAuthorizer>();
        services.AddAuthorizationCore(PermissionManagementPolicies.Configure);
        return services;
    }
}
