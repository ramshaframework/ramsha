using System.Security.Claims;
using Microsoft.Extensions.Options;
using Ramsha.Identity.Shared;
using Ramsha.Security.Claims;

namespace Ramsha.Identity.Domain;

/// <summary>Replaces global role claims from the live Identity directory. No fallback to stale token roles.</summary>
public sealed class IdentityDynamicRoleClaimsContributor<TId>(
    IIdentityRoleMembershipReader<TId> memberships,
    IOptions<RamshaIdentityDynamicClaimsOptions> options) : IRamshaDynamicClaimsContributor
    where TId : IEquatable<TId>
{
    // ASP.NET may authenticate several schemes separately and merge their principals
    // afterward. Pin the local actor across this scoped contributor, not just within
    // one principal, so that merge cannot combine different users' authority.
    private readonly object _subjectSync = new();
    private bool _subjectObserved;
    private bool _observedMissingSubject;
    private TId? _observedSubject;

    /// <inheritdoc />
    public int Order => int.MaxValue;

    /// <inheritdoc />
    public async Task ContributeAsync(RamshaDynamicClaimsContext context, CancellationToken cancellationToken = default)
    {
        var configuration = options.Value;
        if (!configuration.Enabled)
        {
            return;
        }

        var identities = context.Principal.Identities.ToArray();
        var authenticated = identities.Where(x => x.IsAuthenticated).ToArray();
        var selected = authenticated.Where(x => configuration.AuthenticationTypes.Count == 0 ||
            configuration.AuthenticationTypes.Contains(x.AuthenticationType!)).ToArray();
        if (selected.Length == 0)
        {
            return;
        }

        if (selected.Length != authenticated.Length)
        {
            throw InvalidIdentity();
        }

        var subjects = new List<TId>();
        var missingSubject = false;
        foreach (var identity in selected)
        {
            var ids = identity.Claims.Where(x => x.Type == RamshaClaimsTypes.UserId || x.Type == ClaimTypes.NameIdentifier || x.Type == "sub")
                .Select(x => x.Value).Distinct(StringComparer.Ordinal).ToArray();
            if (ids.Length == 0)
            {
                missingSubject = true;
            }

            foreach (var value in ids)
            {
                TId? parsed;
                try
                {
                    parsed = RamshaTypeHelpers.ConvertId<TId>(value);
                }
                catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidCastException or OverflowException or NotSupportedException)
                {
                    missingSubject = true;
                    continue;
                }

                if (string.IsNullOrWhiteSpace(value) || parsed is null || EqualityComparer<TId>.Default.Equals(parsed, default!))
                {
                    missingSubject = true;
                    continue;
                }

                subjects.Add(parsed);
            }
        }

        if (subjects.Distinct().Skip(1).Any())
        {
            throw InvalidIdentity();
        }

        var unidentified = missingSubject || subjects.Count == 0;
        lock (_subjectSync)
        {
            if (_subjectObserved && (_observedMissingSubject != unidentified ||
                (!unidentified && !EqualityComparer<TId>.Default.Equals(_observedSubject!, subjects[0]))))
            {
                throw InvalidIdentity();
            }

            _subjectObserved = true;
            _observedMissingSubject = unidentified;
            if (!unidentified)
            {
                _observedSubject = subjects[0];
            }
        }

        // IsInRole iterates all identities, not just authenticated ones. Remove aliases
        // from ALL identities in this owned principal so an auxiliary identity cannot retain Admin.
        var types = new HashSet<string>(configuration.AdditionalRoleClaimTypes, StringComparer.Ordinal)
        {
            RamshaClaimsTypes.Role, ClaimTypes.Role, "role", "roles"
        };
        foreach (var identity in identities)
        {
            types.Add(identity.RoleClaimType);
        }

        foreach (var identity in identities)
        {
            foreach (var claim in identity.Claims.Where(x => types.Contains(x.Type)).ToArray())
            {
                identity.RemoveClaim(claim);
            }
        }

        if (missingSubject || subjects.Count == 0)
        {
            return; // No verified local identifier means no local role authority.
        }

        var snapshot = await memberships.ReadAsync(subjects[0], cancellationToken);
        if (!snapshot.Exists || snapshot.IsLockedOut)
        {
            return;
        }

        foreach (var identity in selected)
        {
            foreach (var role in snapshot.Roles.Distinct(StringComparer.Ordinal))
            {
                identity.AddClaim(new Claim(identity.RoleClaimType, role));
                if (identity.RoleClaimType != RamshaClaimsTypes.Role)
                {
                    identity.AddClaim(new Claim(RamshaClaimsTypes.Role, role));
                }
            }
        }
    }

    private static RamshaErrorException InvalidIdentity() => new(RamshaResultStatus.Unauthenticated);
}
