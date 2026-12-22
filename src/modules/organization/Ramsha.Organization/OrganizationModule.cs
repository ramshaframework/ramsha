using Ramsha.Organization.Api;
using Ramsha.Organization.Persistence;

namespace Ramsha.Organization;

/// <summary>
/// Optional built-in organization module. No Identity dependency, bootstrap
/// account, migration execution, or automatic grant seeding.
/// </summary>
public class OrganizationModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<OrganizationApiModule>().DependsOn<OrganizationPersistenceModule>();
}
