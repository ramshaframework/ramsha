namespace Ramsha;

/// <summary>
/// Query pagination parameters specifying page size and 1-based page number.
/// </summary>
public record PaginationParams(int PageSize = 10, int PageNumber = 1);

/// <summary>
/// Represents a successful result carrying a page of items and pagination metadata.
/// </summary>
public record PagedResult<T>(List<T> Value, RamshaPagedInfo PagedInfo)
    : SuccessResult<List<T>>(Value), IRamshaPagedResult;

/// <summary>
/// Represents a 200 OK success result that carries a value.
/// </summary>
public record SuccessResult<TValue>(TValue Value, RamshaResultStatus Status = RamshaResultStatus.OK)
    : RamshaResult<TValue>(Status), IRamshaValueSuccessResult
{
    /// <inheritdoc />
    public override bool Succeeded => true;

    /// <inheritdoc />
    public override TValue? Value { get; } = Value;

    object IRamshaValueSuccessResult.Value => Value!;

    /// <summary>Implicitly wraps this success result in a completed <see cref="Task{IRamshaResult}"/>.</summary>
    public static implicit operator Task<IRamshaResult>(SuccessResult<TValue> result)
        => Task.FromResult<IRamshaResult>(result);
}

/// <summary>
/// Represents a successful result without a value payload.
/// </summary>
public record SuccessResult(RamshaResultStatus Status = RamshaResultStatus.OK)
    : RamshaResult(Status), IRamshaSuccessResult
{
    /// <inheritdoc />
    public override bool Succeeded => true;
}
