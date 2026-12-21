using Microsoft.AspNetCore.Mvc;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Base controller for JSON API endpoints automatically prefixed with <c>api/</c>.
/// </summary>
[ApiController]
[ControllerRoutePrefix("api/")]
public abstract class RamshaApiController : RamshaControllerBase
{
}
