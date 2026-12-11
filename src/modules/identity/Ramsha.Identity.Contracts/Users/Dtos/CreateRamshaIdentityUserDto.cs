using Ramsha.Identity.Shared;
using Ramsha.Localization;
using System.ComponentModel.DataAnnotations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Ramsha.Identity.Contracts;

public class CreateRamshaIdentityUserDto
{
    [LocalizedRequired<RamshaIdentityResource>]
    public string Username { get; set; } = string.Empty;
    [LocalizedRequired<RamshaIdentityResource>]
    public string Password { get; set; } = string.Empty;
    [LocalizedEmailAddress<RamshaIdentityResource>]
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string[]? Roles { get; set; } 

}

