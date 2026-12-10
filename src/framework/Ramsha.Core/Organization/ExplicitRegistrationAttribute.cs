namespace Ramsha;

/// <summary>Exclude opt-in module types from assembly-wide conventional discovery.
/// The owning module registers these types explicitly when enabled.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ExplicitRegistrationAttribute : Attribute;
