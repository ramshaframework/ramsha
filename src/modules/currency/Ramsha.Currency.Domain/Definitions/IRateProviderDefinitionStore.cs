using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public interface IRateProviderDefinitionStore
{
    Task<RateProviderDefinition?> FindAsync(string code);
    Task<IReadOnlyList<RateProviderDefinition>> GetAllAsync();

}
