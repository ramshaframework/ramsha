namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Envelope wrapping a local event queued inside a unit of work.
/// </summary>
/// <param name="Data">The event payload object to publish during unit-of-work completion.</param>
public record UoWLocalEvent(object Data);
