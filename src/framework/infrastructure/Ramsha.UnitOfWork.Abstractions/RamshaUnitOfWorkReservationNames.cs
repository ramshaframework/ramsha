namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Well-known reservation names used to coordinate reserved units of work across framework layers.
/// </summary>
public static class RamshaUnitOfWorkReservationNames
{
    /// <summary>
    /// Reservation name used by MVC actions and request middleware to wrap action execution in a single unit of work.
    /// </summary>
    public const string ActionUnitOfWorkReservationName = "_ActionUnitOfWork";
}
