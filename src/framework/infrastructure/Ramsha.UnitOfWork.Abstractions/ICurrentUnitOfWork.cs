namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Provides access to the ambient unit of work and resolves the innermost active unit.
/// </summary>
public interface ICurrentUnitOfWork : IUnitOfWorkAccessor
{
    /// <summary>
    /// Returns the innermost unit of work that is neither reserved, disposed, nor completed,
    /// or <see langword="null"/> if none is active.
    /// </summary>
    IUnitOfWork? GetActive();
}
