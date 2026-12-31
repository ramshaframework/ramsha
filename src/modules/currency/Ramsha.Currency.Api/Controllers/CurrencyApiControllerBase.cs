using Ramsha.AspNetCore.Mvc;
using Ramsha;
using Ramsha.Currency.Contracts;
using Ramsha.Currency.Shared;
using Contracts = Ramsha.Currency.Contracts;

namespace Ramsha.Currency.Api;

[ControllerRoutePrefix("api/currency/")]
public abstract class CurrencyApiControllerBase : RamshaApiController
{

}
