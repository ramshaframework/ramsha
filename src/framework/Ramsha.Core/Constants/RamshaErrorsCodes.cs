namespace Ramsha;

/// <summary>
/// Standard string error codes corresponding to <see cref="RamshaResultStatus"/> values.
/// </summary>
public static class RamshaErrorsCodes
{
    /// <summary>Code for missing resources.</summary>
    public const string NOT_FOUND = nameof(RamshaResultStatus.NotFound);

    /// <summary>Code for unknown errors.</summary>
    public const string ERROR = nameof(RamshaResultStatus.Unknown);

    /// <summary>Code for network errors.</summary>
    public const string NETWORK_ERROR = nameof(RamshaResultStatus.NetworkError);

    /// <summary>Code for unexpected errors.</summary>
    public const string UNEXPECTED_ERROR = nameof(RamshaResultStatus.Unexpected);

    /// <summary>Code for aborted operations.</summary>
    public const string ABORTED = nameof(RamshaResultStatus.Aborted);

    /// <summary>Code for unauthenticated requests.</summary>
    public const string UNAUTHENTICATED = nameof(RamshaResultStatus.Unauthenticated);

    /// <summary>Code for forbidden requests.</summary>
    public const string FORBIDDEN = nameof(RamshaResultStatus.Forbidden);

    /// <summary>Code for payment-required responses.</summary>
    public const string PAYMENT_REQUIRED = nameof(RamshaResultStatus.PaymentRequired);

    /// <summary>Code for invalid requests or validation failures.</summary>
    public const string INVALID = nameof(RamshaResultStatus.Invalid);

    /// <summary>Code for semantically unprocessable data.</summary>
    public const string UNPROCESSABLE_DATA = nameof(RamshaResultStatus.UnprocessableData);

    /// <summary>Code for state or concurrency conflicts.</summary>
    public const string CONFLICT = nameof(RamshaResultStatus.Conflict);

    /// <summary>Code for requests sent to the wrong context.</summary>
    public const string WRONG_CONTEXT = nameof(RamshaResultStatus.WrongContext);

    /// <summary>Code for rate-limited requests.</summary>
    public const string TOO_MANY_REQUESTS = nameof(RamshaResultStatus.TooManyRequests);

    /// <summary>Code for internal server errors.</summary>
    public const string INTERNAL_ERROR = nameof(RamshaResultStatus.InternalError);

    /// <summary>Code for unavailable services.</summary>
    public const string SERVICE_UNAVAILABLE = nameof(RamshaResultStatus.CriticalServiceUnavailable);

    /// <summary>Code for unimplemented operations.</summary>
    public const string NOT_IMPLEMENTED = nameof(RamshaResultStatus.CriticalNotImplemented);

    /// <summary>Code for insufficient storage errors.</summary>
    public const string INSUFFICIENT_STORAGE = nameof(RamshaResultStatus.CriticalInsufficientStorage);

    /// <summary>Code for timeout errors.</summary>
    public const string TIMEOUT = nameof(RamshaResultStatus.CriticalTimeout);

    /// <summary>Code for invalid three-letter ISO currency codes.</summary>
    public const string InvalidCurrencyCode = "Currency:InvalidCode";
}
