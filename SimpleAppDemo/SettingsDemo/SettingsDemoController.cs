using System.Data.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Ramsha.EntityFrameworkCore;
using Ramsha.Security.Users;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Application;
using Ramsha.SettingsManagement.Persistence;
using Ramsha.UnitOfWork.Abstractions;

namespace SimpleAppDemo.SettingsDemo;

/// <summary>Development diagnostics only. Management writes use the real /api/settings endpoints.</summary>
[ApiController]
[Route("api/demo/settings")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SettingsDemoController(IHostEnvironment environment, IConfiguration configuration,
    ISettingResolver resolver, ICurrentUser user, IUnitOfWorkManager work,
    IDbContextProvider<ISettingsManagementDbContext> contexts) : ControllerBase
{
    private bool Enabled => environment.IsDevelopment() && configuration.GetValue<bool>("SettingsDemo:Enabled");

    [HttpGet("effective")]
    public async Task<IActionResult> Effective()
    {
        if (!Enabled) return NotFound();
        return Ok(new
        {
            userId = user.Id,
            language = await resolver.ResolveAsync<string>(DemoSettings.Language),
            pageSize = await resolver.ResolveAsync<int>(DemoSettings.PageSize),
            notificationsEnabled = await resolver.ResolveAsync<bool>(DemoSettings.NotificationsEnabled),
            title = await resolver.ResolveAsync<string>(DemoSettings.Title)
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

    [HttpPost("database")]
    [Authorize(Policy = SettingsAuthorizationPolicies.Manage)]
    public async Task<IActionResult> InitializeDatabase()
    {
        if (!Enabled) return NotFound();
        var settingsConnection = configuration.GetConnectionString("SettingsManagement");
        var appConnection = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(settingsConnection) || string.IsNullOrWhiteSpace(appConnection))
            return BadRequest("Configure a separate SettingsManagement demo database first.");
        var settings = new DbConnectionStringBuilder { ConnectionString = settingsConnection };
        var application = new DbConnectionStringBuilder { ConnectionString = appConnection };
        if (!settings.TryGetValue("Database", out var settingsName) || !application.TryGetValue("Database", out var appName)
            || string.IsNullOrWhiteSpace(settingsName?.ToString()) || string.Equals(settingsName.ToString(), appName?.ToString(), StringComparison.OrdinalIgnoreCase))
            return BadRequest("The demo initializer requires a database name different from the main application database.");
        // Isolated sample DB only: no automatic migrations, ALTERs, deletion, or data cleanup.
        using var unit = work.Begin(new UnitOfWorkOptions { IsTransactional = false }, requiresNew: true);
        var context = await contexts.GetDbContextAsync();
        if (!string.Equals(context.Database.GetDbConnection().Database, settingsName.ToString(), StringComparison.Ordinal))
            return BadRequest("The settings context is not using the configured isolated database.");
        var created = await context.Database.EnsureCreatedAsync();
        // Validate the current schema even if the DB already existed. Do not silently accept an old table.
        await context.Settings.AsNoTracking().Select(s => s.ConcurrencyStamp).Take(1).ToListAsync();
        await unit.CompleteAsync();
        return Ok(new { created, database = settingsName, note = "Existing schemas are not upgraded. Use a new empty demo database or apply migrations explicitly." });
    }
}
