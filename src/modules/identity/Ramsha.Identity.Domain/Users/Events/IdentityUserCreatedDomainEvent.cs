namespace Ramsha.Identity.Domain;

/// <summary>Domain event raised when a new identity user is created.</summary>
public record IdentityUserCreatedDomainEvent<TUser>(TUser User);
