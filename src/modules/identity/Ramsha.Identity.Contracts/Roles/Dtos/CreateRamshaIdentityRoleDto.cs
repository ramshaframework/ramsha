using System.ComponentModel.DataAnnotations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Ramsha.Identity.Contracts;


public class CreateRamshaIdentityRoleDto
{
    [Required, StringLength(256)]
    public string Name { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}




