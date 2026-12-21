namespace Ramsha;

/// <summary>
/// Represents an HTTP 204 No Content success result.
/// </summary>
public record NoContentResult() : SuccessResult(RamshaResultStatus.NoContent)
{
}
