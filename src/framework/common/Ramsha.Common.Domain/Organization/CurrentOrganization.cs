namespace Ramsha.Common.Domain;

/// <summary>Ambient organization scope, also usable by jobs. Change is trusted server
/// code, NOT an authorization operation. HTTP selections must be validated first.</summary>
public sealed class CurrentOrganization : ICurrentOrganization
{
    private readonly AsyncLocal<OrganizationContext?> current = new();
    public Guid? CompanyId => current.Value?.CompanyId;
    public Guid? BranchId => current.Value?.BranchId;
    public Guid RequireCompanyId() => CompanyId ?? throw new RamshaErrorException((RamshaResultStatus)400, "Company context is required.");
    public Guid RequireBranchId() => BranchId ?? throw new RamshaErrorException((RamshaResultStatus)400, "Branch context is required.");
    public IDisposable Change(Guid? companyId, Guid? branchId = null)
    {
        if (companyId == Guid.Empty || branchId == Guid.Empty || branchId.HasValue && !companyId.HasValue)
            throw new RamshaErrorException((RamshaResultStatus)400, "Invalid organization selection.");
        var previous = current.Value;
        current.Value = new(companyId, branchId);
        return new Restore(() => current.Value = previous);
    }
    private sealed class Restore(Action action) : IDisposable
    {
        private Action? restore = action;
        public void Dispose() => Interlocked.Exchange(ref restore, null)?.Invoke();
    }
}
