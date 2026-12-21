using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.UnitOfWork;

/// <summary>
/// Convenience extension methods for <see cref="IUnitOfWork"/>.
/// </summary>
public static class UnitOfWorkExtensions
{
    /// <summary>
    /// Determines whether <paramref name="unitOfWork"/> is reserved under the given <paramref name="reservationName"/>.
    /// </summary>
    /// <param name="unitOfWork">The unit of work to inspect.</param>
    /// <param name="reservationName">The reservation name to match.</param>
    /// <returns><see langword="true"/> if reserved for <paramref name="reservationName"/>; otherwise, <see langword="false"/>.</returns>
    public static bool IsReservedFor(this IUnitOfWork unitOfWork, string reservationName)
    {
        return unitOfWork.IsReserved && unitOfWork.ReservationName == reservationName;
    }
}
