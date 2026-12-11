namespace Ramsha.Permissions.Contracts;

public sealed class EffectivePermissionsRequest
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public List<string>? Permissions { get; set; }
}
