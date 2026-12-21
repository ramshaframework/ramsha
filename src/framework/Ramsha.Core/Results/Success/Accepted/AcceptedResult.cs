namespace Ramsha;

/// <summary>
/// Represents an HTTP 202 Accepted result carrying metadata for a queued asynchronous job.
/// </summary>
public record AcceptedResult(JobInfo Value)
    : SuccessResult<JobInfo>(Value, RamshaResultStatus.Accepted)
{
    /// <summary>Initializes an <see cref="AcceptedResult"/> directly from job descriptor values.</summary>
    public AcceptedResult(
        string jobId,
        string? description = null,
        JobStatus status = JobStatus.Unknown,
        DateTime? estimatedToStartAt = null,
        TimeSpan? estimatedRunningDuration = null)
        : this(new JobInfo(jobId, description, status, estimatedToStartAt, estimatedRunningDuration))
    {
    }
}
