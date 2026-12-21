using System.Security.Claims;

namespace Ramsha.Security.Claims;

/// <summary>
/// Options registering claims principal transformers and external-to-Ramsha claim type mappings.
/// </summary>
public class RamshaClaimsPrincipalFactoryOptions
{
    /// <summary>
    /// Gets the ordered list of <see cref="IRamshaClaimsPrincipalTransformer"/> types to execute.
    /// </summary>
    public ITypeList<IRamshaClaimsPrincipalTransformer> Transformers { get; }

    /// <summary>
    /// Gets or sets a map from Ramsha canonical claim types to candidate source claim types.
    /// </summary>
    public Dictionary<string, List<string>> ClaimsMap { get; set; }

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaClaimsPrincipalFactoryOptions"/> with default OIDC/WS-Fed mappings.
    /// </summary>
    public RamshaClaimsPrincipalFactoryOptions()
    {
        Transformers = new TypeList<IRamshaClaimsPrincipalTransformer>();

        ClaimsMap = new Dictionary<string, List<string>>
        {
            { RamshaClaimsTypes.Username, new List<string> { "preferred_username", "unique_name", ClaimTypes.Name } },
            { RamshaClaimsTypes.Name, new List<string> { "given_name", ClaimTypes.GivenName } },
            { RamshaClaimsTypes.SurName, new List<string> { "family_name", ClaimTypes.Surname } },
            { RamshaClaimsTypes.Role, new List<string> { "role", "roles", ClaimTypes.Role } },
            { RamshaClaimsTypes.Email, new List<string> { "email", ClaimTypes.Email } }
        };
    }
}
