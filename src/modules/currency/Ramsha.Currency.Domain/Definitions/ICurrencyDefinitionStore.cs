using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;


public interface ICurrencyDefinitionStore
{
    Task<CurrencyDefinition?> FindAsync(string code);
    Task<IReadOnlyList<CurrencyDefinition>> GetAllAsync();

}
