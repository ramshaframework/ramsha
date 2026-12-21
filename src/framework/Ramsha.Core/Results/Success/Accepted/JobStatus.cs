namespace Ramsha;

/// <summary>
/// Represents the status of an asynchronous job or operation.
/// </summary>
public enum JobStatus
{
    /// <summary>Status has not been determined.</summary>
    Unknown,

    /// <summary>Job is queued and waiting to execute.</summary>
    Pending,

    /// <summary>Job is currently executing.</summary>
    Running,

    /// <summary>Job execution is paused.</summary>
    Paused,

    /// <summary>Job finished successfully.</summary>
    Completed,

    /// <summary>Job terminated with an error.</summary>
    Failed,

    /// <summary>Job was cancelled prior to completion.</summary>
    Cancelled,

    /// <summary>Job was intentionally skipped.</summary>
    Skipped,

    /// <summary>Job expired before executing.</summary>
    Expired
}
