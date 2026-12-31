using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public interface ICurrencyDefiner
{
    void Define(ICurrencyDefinitionContext context);
}
