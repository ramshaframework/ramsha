using Ramsha.Authorization;

namespace Ramsha.Tests;

public sealed class TestUserPermissionResolver() : PermissionValueResolver("U")
{
    public override Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
        => Task.FromResult(PermissionStatus.None);
}

public sealed class TestRolePermissionResolver() : PermissionValueResolver("R")
{
    public override Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
        => Task.FromResult(PermissionStatus.None);
}
