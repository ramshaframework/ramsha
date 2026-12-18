using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Ramsha.Core;
using Ramsha.Identity.Shared;

using static Ramsha.Identity.Shared.RamshaIdentityErrorsCodes;

namespace Ramsha.Identity.Domain;

public static class IdentityResultExtensions
{
    public static RamshaErrorResult MapToRamshaError(
     this IdentityResult result,
     RamshaResultStatus status = RamshaResultStatus.Invalid)
    {
        List<NamedError> errors = result
        .Errors
        .Select(e => e is LocalizedIdentityError localized
            ? new NamedError(e.Code, Code: e.Code).WithLocalizedMessage<RamshaIdentityResource>(localized.LocalizationKey, localized.Arguments)
            : e.Code == "Identity:Roles:SystemRoleProtected"
                ? new NamedError(e.Code, Code: e.Code).WithLocalizedMessage<RamshaIdentityResource>("Identity:Roles:SystemRoleProtected")
                : new NamedError(e.Code, e.Description, e.Code))
        .ToList();

        return new RamshaErrorResult(status, Default, Errors: errors)
            .WithLocalizedMessage<RamshaIdentityResource>("Identity:Messages:OperationFailed");
    }
}
