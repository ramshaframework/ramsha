using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Ramsha.Security.Users;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Application;

namespace SimpleAppDemo.SettingsDemo;

/// <summary>Development diagnostics only. Management writes use the real /api/settings endpoints.</summary>
[ApiController]
[Route("api/demo/settings")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SettingsDemoController(IHostEnvironment environment, IConfiguration configuration,
    ISettingResolver resolver, ICurrentUser user) : ControllerBase
{
    private bool Enabled => environment.IsDevelopment() && configuration.GetValue<bool>("SettingsDemo:Enabled");

    [HttpGet("effective")]
    public async Task<IActionResult> Effective()
    {
        if (!Enabled) return NotFound();
        // Explicit safe names only: do not export the full group (which includes an encrypted secret).
        var values = await resolver.ResolveManyAsync([DemoSettings.Language, DemoSettings.PageSize,
            DemoSettings.NotificationsEnabled, DemoSettings.Title]);
        return Ok(new
        {
            userId = user.Id,
            language = values[DemoSettings.Language],
            pageSize = values[DemoSettings.PageSize],
            notificationsEnabled = values[DemoSettings.NotificationsEnabled],
            title = values[DemoSettings.Title]
        });
    }

    [HttpGet("secret-status")]
    [Authorize(Policy = SettingsAuthorizationPolicies.Manage)]
    public async Task<IActionResult> SecretStatus()
    {
        if (!Enabled) return NotFound();
        // Exercise server-side decryption without returning the secret itself.
        var secret = await resolver.ResolveAsync<string>(DemoSettings.ApiKey);
        return Ok(new { configured = secret is not null });
    }

}
