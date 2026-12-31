using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class MemoryRateValueResolver(IExchangeRateStore store)
 : ProviderRateValueResolver("M", store)
{

}
