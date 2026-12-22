using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Common.Application;

namespace Ramsha.Identity.Application;

internal interface IIdentityServiceFacade
{
}

internal static class IdentityServiceKeys
{
    internal static readonly object User = new();
    internal static readonly object Role = new();
}

internal sealed record IdentityServiceBinding(string Name, Type Contract, Type Implementation, object BackendKey);
internal sealed record IdentityServiceBindings(IReadOnlyList<IdentityServiceBinding> Items);

internal static class IdentityServiceRegistration
{
    internal static void Validate(string name, Type contract, Type implementation)
    {
        if (implementation.IsAbstract || implementation.IsInterface || implementation.ContainsGenericParameters
            || !typeof(RamshaService).IsAssignableFrom(implementation) || !contract.IsAssignableFrom(implementation))
        {
            throw new RamshaException(
                $"Identity {name} service '{implementation.FullName}' must be a concrete, closed RamshaService implementing " +
                $"the configured contract '{contract}'. Check the selected DTO and identity key types. " +
                "Use the matching RamshaIdentityUserServiceBase / RamshaIdentityRoleServiceBase specialization, " +
                "or keep the existing advanced generic service.");
        }
    }

    internal static IdentityServiceBinding Register(
        IServiceCollection services,
        string name,
        (Type InterfaceType, Type ImplementationType) backend,
        (Type InterfaceType, Type ImplementationType) legacy,
        Type? replacement,
        object key)
    {
        if (replacement is not null && legacy.ImplementationType != backend.ImplementationType)
        {
            throw new RamshaException(
                $"Identity {name} service has both a legacy type replacement and Replace{name}Service configuration. " +
                "Choose one replacement mechanism for this service.");
        }

        var selected = replacement ?? legacy.ImplementationType;
        Validate(name, backend.InterfaceType, selected);
        // Always retain the original generic implementation. Facade base calls
        // use a separate keyed binding, never the selected public contract (which
        // would recurse into the facade itself).
        // Use the explicit two-argument overload (TryAdd), preserving an existing
        // concrete registration just like the original application registration.
        services.AddRamshaService(backend.ImplementationType, customServiceInterface: null);
        services.AddKeyedTransient(
            backend.InterfaceType,
            key,
            (provider, _) => provider.GetRequiredService(backend.ImplementationType));
        services.AddRamshaService(selected, backend.InterfaceType);
        if (replacement is not null)
        {
            services.Replace(ServiceDescriptor.Transient(
                backend.InterfaceType,
                provider => provider.GetRequiredService(selected)));
        }

        return new(name, backend.InterfaceType, selected, key);
    }
}

/// <summary>Checks construction in the real startup scope, without calling CRUD,
/// creating a second container, or making database queries itself.</summary>
internal sealed class IdentityServiceValidationContributor(IdentityServiceBindings? bindings = null) : IInitHookContributor
{
    public Task OnInitialize(InitContext context)
    {
        // Ramsha discovers init-contributor types across loaded assemblies,
        // including hosts which have not enabled Identity at all.
        foreach (var binding in bindings?.Items ?? [])
        {
            try
            {
                var service = context.ServiceProvider.GetRequiredService(binding.Contract);
                if (!binding.Contract.IsInstanceOfType(service))
                {
                    throw new InvalidOperationException("The DI factory returned an incompatible service.");
                }

                if (service is IIdentityServiceFacade)
                {
                    context.ServiceProvider.GetRequiredKeyedService(binding.Contract, binding.BackendKey);
                }
            }
            catch (Exception error)
            {
                throw new RamshaException(
                    $"Cannot initialize Identity {binding.Name} service '{binding.Implementation.FullName}' " +
                    $"for contract '{binding.Contract}'. Check its constructor dependencies and Identity manager/store registrations.",
                    error);
            }
        }

        return Task.CompletedTask;
    }
}
