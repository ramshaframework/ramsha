namespace Ramsha.Common.Domain;

/// <summary>
/// Ambient organization scope, also usable by jobs. Change is trusted server
/// code, NOT an authorization operation. HTTP selections must be validated first.
/// </summary>
public sealed class CurrentOrganization : ICurrentOrganization
{
    private readonly AsyncLocal<OrganizationContext?> _current = new();

    /// <inheritdoc />
    public Guid? CompanyId => _current.Value?.CompanyId;

    /// <inheritdoc />
    public Guid? BranchId => _current.Value?.BranchId;

    /// <inheritdoc />
    public Guid RequireCompanyId()
        => CompanyId ?? throw new RamshaErrorException((RamshaResultStatus)400, "Company context is required.");

    /// <inheritdoc />
    public Guid RequireBranchId()
        => BranchId ?? throw new RamshaErrorException((RamshaResultStatus)400, "Branch context is required.");

    /// <inheritdoc />
    public IDisposable Change(Guid? companyId, Guid? branchId = null)
    {
        if (companyId == Guid.Empty || branchId == Guid.Empty || (branchId.HasValue && !companyId.HasValue))
        {
            throw new RamshaErrorException((RamshaResultStatus)400, "Invalid organization selection.");
        }

        var previous = _current.Value;
        _current.Value = new(companyId, branchId);
        return new Restore(() => _current.Value = previous);
    }

    private sealed class Restore(Action action) : IDisposable
    {
        private Action? _restore = action;

        public void Dispose() => Interlocked.Exchange(ref _restore, null)?.Invoke();
    }
}
