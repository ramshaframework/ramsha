using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.AspNetCore.Security.Claims;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Shared;
using Ramsha.Security.Claims;

namespace Ramsha.Tests;

public class DynamicClaimsTests
{
    private static ClaimsPrincipal Principal(string id, string role = "StaleAdmin", string roleType = ClaimTypes.Role,
        string authenticationType = "test") => new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, id), new Claim(roleType, role), new Claim("tenant-tag", "preserved")],
            authenticationType, ClaimTypes.Name, roleType));

    private static RamshaDynamicClaimsTransformer Transformer<TId>(IIdentityRoleMembershipReader<TId> reader,
        RamshaIdentityDynamicClaimsOptions? options = null) where TId : IEquatable<TId>
        => new([new IdentityDynamicRoleClaimsContributor<TId>(reader, Options.Create(options ?? new()))]);

    [Fact]
    public async Task Dynamic_roles_replace_old_claims_on_a_clone_and_are_idempotent_without_claim_markers()
    {
        var id = Guid.NewGuid(); var roles = new Mock<IIdentityRoleMembershipReader<Guid>>();
        roles.Setup(x => x.ReadAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IdentityRoleMembershipSnapshot(true, false, ["Reader", "Reader"]));
        var original = Principal(id.ToString(), roleType: "app-role");
        original.AddIdentity(new ClaimsIdentity([new Claim("roles", "HiddenAdmin"), new Claim(ClaimTypes.Role, "HiddenAdmin")]));
        var transformer = Transformer(roles.Object);
        var parallel = await Task.WhenAll(transformer.TransformAsync(original), transformer.TransformAsync(original));
        var result = parallel[0];
        Assert.Same(result, parallel[1]); Assert.NotSame(original, result);
        Assert.Same(result, await transformer.TransformAsync(result));
        Assert.True(original.IsInRole("StaleAdmin"));
        Assert.False(result.IsInRole("StaleAdmin")); Assert.False(result.IsInRole("HiddenAdmin"));
        Assert.True(result.IsInRole("Reader")); Assert.Equal("preserved", result.FindFirst("tenant-tag")!.Value);
        Assert.Single(result.Claims.Where(x => x.Type == "app-role" && x.Value == "Reader"));
        Assert.Single(result.Claims.Where(x => x.Type == RamshaClaimsTypes.Role && x.Value == "Reader"));
        Assert.Empty(result.FindAll("roles"));
        roles.Verify(x => x.ReadAsync(id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Missing_or_locked_users_never_keep_token_roles(bool exists, bool locked)
    {
        var id = Guid.NewGuid(); var roles = new Mock<IIdentityRoleMembershipReader<Guid>>();
        roles.Setup(x => x.ReadAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IdentityRoleMembershipSnapshot(exists, locked, ["StaleAdmin"]));
        var result = await Transformer(roles.Object).TransformAsync(Principal(id.ToString()));
        Assert.False(result.IsInRole("StaleAdmin")); Assert.Empty(result.FindAll(ClaimTypes.Role));
    }

    [Fact]
    public async Task Failed_role_reads_are_pinned_failures_not_stale_claim_fallbacks()
    {
        var id = Guid.NewGuid(); var roles = new Mock<IIdentityRoleMembershipReader<Guid>>();
        roles.Setup(x => x.ReadAsync(id, It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("store unavailable"));
        var original = Principal(id.ToString()); var transformer = Transformer(roles.Object);
        await Assert.ThrowsAsync<InvalidOperationException>(() => transformer.TransformAsync(original));
        await Assert.ThrowsAsync<InvalidOperationException>(() => transformer.TransformAsync(original));
        roles.Verify(x => x.ReadAsync(id, It.IsAny<CancellationToken>()), Times.Once);
        Assert.True(original.IsInRole("StaleAdmin")); // Failure never returns this original as the authorized result.
    }

    [Fact]
    public async Task Conflicting_subjects_cannot_merge_authority_and_malformed_subjects_have_no_local_roles()
    {
        var roles = new Mock<IIdentityRoleMembershipReader<Guid>>(MockBehavior.Strict);
        var original = Principal(Guid.NewGuid().ToString());
        original.AddIdentity(new ClaimsIdentity([new Claim("sub", Guid.NewGuid().ToString()), new Claim("role", "Admin")], "other"));
        await Assert.ThrowsAsync<RamshaErrorException>(() => Transformer(roles.Object).TransformAsync(original));
        var malformed = await Transformer(roles.Object).TransformAsync(Principal("not-a-guid"));
        Assert.False(malformed.IsInRole("StaleAdmin")); roles.VerifyNoOtherCalls();
        var conflicting = Principal(Guid.NewGuid().ToString());
        ((ClaimsIdentity)conflicting.Identity!).AddClaim(new Claim("sub", Guid.NewGuid().ToString()));
        await Assert.ThrowsAsync<RamshaErrorException>(() => Transformer(roles.Object).TransformAsync(conflicting));
    }

    [Fact]
    public async Task String_identity_keys_options_and_anonymous_principals_are_supported()
    {
        var roles = new Mock<IIdentityRoleMembershipReader<string>>();
        roles.Setup(x => x.ReadAsync("local-user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IdentityRoleMembershipSnapshot(true, false, ["LiveRole"]));
        var original = Principal("local-user");
        Assert.True((await Transformer(roles.Object).TransformAsync(original)).IsInRole("LiveRole"));
        var disabled = await Transformer(roles.Object, new() { Enabled = false }).TransformAsync(original);
        Assert.True(disabled.IsInRole("StaleAdmin"));
        var externalOnly = new RamshaIdentityDynamicClaimsOptions(); externalOnly.AuthenticationTypes.Add("local-scheme");
        Assert.True((await Transformer(roles.Object, externalOnly).TransformAsync(original)).IsInRole("StaleAdmin"));
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());
        Assert.Same(anonymous, await Transformer(roles.Object).TransformAsync(anonymous));
        roles.Verify(x => x.ReadAsync("local-user", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Shared_membership_reader_pins_one_query_per_scope_and_copies_role_arrays()
    {
        var id = Guid.NewGuid(); var calls = 0;
        var repository = new Mock<IIdentityUserRepository<RamshaIdentityUser, Guid>>();
        var values = new List<string> { "Reader" };
        repository.Setup(x => x.GetRoleMembershipAsync(id, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => { calls++; return new IdentityRoleMembershipSnapshot(true, false, values); });
        using var first = new IdentityRoleMembershipReader<RamshaIdentityUser, Guid>(repository.Object);
        var results = await Task.WhenAll(first.ReadAsync(id), first.ReadAsync(id));
        Assert.Same(results[0], results[1]); Assert.Equal(1, calls);
        values.Clear(); values.Add("Changed");
        Assert.Equal(new[] { "Reader" }, (await first.ReadAsync(id)).Roles);
        using var next = new IdentityRoleMembershipReader<RamshaIdentityUser, Guid>(repository.Object);
        Assert.Equal(new[] { "Changed" }, (await next.ReadAsync(id)).Roles); Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Http_adapter_composes_existing_host_transformation_and_registration_is_idempotent()
    {
        var id = Guid.NewGuid(); var roles = new Mock<IIdentityRoleMembershipReader<Guid>>();
        roles.Setup(x => x.ReadAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(new IdentityRoleMembershipSnapshot(true, false, ["Live"]));
        var previous = new HostTransformation();
        var services = new ServiceCollection(); services.AddLogging(); services.AddAuthentication();
        services.AddSingleton<IClaimsTransformation>(previous);
        services.AddScoped<IRamshaDynamicClaimsContributor>(_ => new IdentityDynamicRoleClaimsContributor<Guid>(roles.Object, Options.Create(new RamshaIdentityDynamicClaimsOptions())));
        services.AddRamshaDynamicClaimsAuthentication(); services.AddRamshaDynamicClaimsAuthentication();
        using var root = services.BuildServiceProvider(); using var scope = root.CreateScope();
        var adapter = scope.ServiceProvider.GetRequiredService<IClaimsTransformation>();
        Assert.IsType<RamshaDynamicClaimsTransformation>(adapter);
        var original = Principal(id.ToString());
        var result = await adapter.TransformAsync(original);
        Assert.True(result.HasClaim("host-claim", "kept")); Assert.False(original.HasClaim("host-claim", "kept"));
        Assert.True(result.IsInRole("Live")); Assert.False(result.IsInRole("HostAdmin"));
        Assert.Same(result, await adapter.TransformAsync(original)); Assert.Same(result, await adapter.TransformAsync(result));
        Assert.Equal(1, previous.Calls);
    }

    [Fact]
    public async Task Host_registered_after_framework_can_be_composed_by_calling_registration_again()
    {
        var services = new ServiceCollection(); services.AddLogging(); services.AddAuthentication();
        services.AddRamshaDynamicClaimsAuthentication();
        var host = new HostTransformation();
        services.AddSingleton<IClaimsTransformation>(host);
        services.AddRamshaDynamicClaimsAuthentication(); services.AddRamshaDynamicClaimsAuthentication();
        using var root = services.BuildServiceProvider(); using var scope = root.CreateScope();
        var adapter = scope.ServiceProvider.GetRequiredService<IClaimsTransformation>();
        Assert.IsType<RamshaDynamicClaimsTransformation>(adapter);
        Assert.True((await adapter.TransformAsync(Principal("local-user"))).HasClaim("host-claim", "kept"));
        Assert.Equal(1, host.Calls);
    }

    [Fact]
    public async Task Same_subject_on_multiple_identities_is_refreshed_but_mixed_selected_types_are_rejected()
    {
        var id = Guid.NewGuid(); var roles = new Mock<IIdentityRoleMembershipReader<Guid>>();
        roles.Setup(x => x.ReadAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IdentityRoleMembershipSnapshot(true, false, ["Live"]));
        var original = Principal(id.ToString());
        original.AddIdentity(new ClaimsIdentity([new Claim("sub", id.ToString()), new Claim("custom-role", "OtherOld")],
            "other", ClaimTypes.Name, "custom-role"));
        var result = await Transformer(roles.Object).TransformAsync(original);
        Assert.All(result.Identities, identity => Assert.Contains(identity.Claims,
            c => c.Type == identity.RoleClaimType && c.Value == "Live"));
        Assert.False(result.IsInRole("OtherOld")); Assert.False(result.IsInRole("StaleAdmin"));
        roles.Verify(x => x.ReadAsync(id, It.IsAny<CancellationToken>()), Times.Once);
        var options = new RamshaIdentityDynamicClaimsOptions(); options.AuthenticationTypes.Add("test");
        await Assert.ThrowsAsync<RamshaErrorException>(() => Transformer(roles.Object, options).TransformAsync(original));
    }

    [Fact]
    public async Task Missing_identifiers_clear_all_global_aliases_and_preserve_non_role_claims()
    {
        var roles = new Mock<IIdentityRoleMembershipReader<Guid>>(MockBehavior.Strict);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("role", "Old"), new Claim("legacy-role", "Old"), new Claim("organization-scope", "company")], "test"));
        var options = new RamshaIdentityDynamicClaimsOptions(); options.AdditionalRoleClaimTypes.Add("legacy-role");
        var result = await Transformer(roles.Object, options).TransformAsync(principal);
        Assert.Empty(result.FindAll("role")); Assert.Empty(result.FindAll("legacy-role"));
        Assert.True(result.HasClaim("organization-scope", "company")); roles.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Reader_failure_is_shared_by_all_principals_for_user_in_scope()
    {
        var id = Guid.NewGuid(); var repository = new Mock<IIdentityUserRepository<RamshaIdentityUser, Guid>>();
        repository.Setup(x => x.GetRoleMembershipAsync(id, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NotSupportedException("custom store has no live-membership reader"));
        using var reader = new IdentityRoleMembershipReader<RamshaIdentityUser, Guid>(repository.Object);
        var transformer = Transformer(reader);
        await Assert.ThrowsAsync<NotSupportedException>(() => transformer.TransformAsync(Principal(id.ToString())));
        await Assert.ThrowsAsync<NotSupportedException>(() => transformer.TransformAsync(Principal(id.ToString())));
        repository.Verify(x => x.GetRoleMembershipAsync(id, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Separately_authenticated_schemes_cannot_merge_different_local_subjects_in_one_scope()
    {
        var first = Guid.NewGuid(); var second = Guid.NewGuid();
        var roles = new Mock<IIdentityRoleMembershipReader<Guid>>();
        roles.Setup(x => x.ReadAsync(first, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IdentityRoleMembershipSnapshot(true, false, ["Live"]));
        var transformer = Transformer(roles.Object);
        Assert.True((await transformer.TransformAsync(Principal(first.ToString(), authenticationType: "cookie"))).IsInRole("Live"));
        Assert.True((await transformer.TransformAsync(Principal(first.ToString(), authenticationType: "jwt"))).IsInRole("Live"));
        await Assert.ThrowsAsync<RamshaErrorException>(() => transformer.TransformAsync(Principal(second.ToString(), authenticationType: "jwt")));
        roles.Verify(x => x.ReadAsync(second, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Domain_registration_uses_replacement_user_and_key_and_preserves_custom_reader()
    {
        var repository = new Mock<IIdentityUserRepository<StringUser, string>>();
        repository.Setup(x => x.GetRoleMembershipAsync("user-42", It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IdentityRoleMembershipSnapshot(true, false, ["ReplacementRole"]));
        var services = new ServiceCollection();
        services.PrepareOptions<RamshaTypeReplacementOptions>(o => o.ReplaceIdentityEntities<StringUser, StringRole, string>());
        services.AddSingleton(repository.Object);
        services.AddRamshaIdentityDomainServices();
        using (var root = services.BuildServiceProvider())
        using (var scope = root.CreateScope())
        {
            Assert.IsType<IdentityRoleMembershipReader<StringUser, string>>(
                scope.ServiceProvider.GetRequiredService<IIdentityRoleMembershipReader<string>>());
            var transformer = new RamshaDynamicClaimsTransformer(scope.ServiceProvider.GetServices<IRamshaDynamicClaimsContributor>());
            Assert.True((await transformer.TransformAsync(Principal("user-42"))).IsInRole("ReplacementRole"));
        }
        var custom = new Mock<IIdentityRoleMembershipReader<string>>().Object;
        var withCustom = new ServiceCollection();
        withCustom.PrepareOptions<RamshaTypeReplacementOptions>(o => o.ReplaceIdentityEntities<StringUser, StringRole, string>());
        withCustom.AddSingleton(custom); withCustom.AddRamshaIdentityDomainServices();
        using var customRoot = withCustom.BuildServiceProvider();
        Assert.Same(custom, customRoot.GetRequiredService<IIdentityRoleMembershipReader<string>>());
    }

    [Fact]
    public async Task Authoritative_identity_roles_run_after_ordinary_security_contributors()
    {
        var id = Guid.NewGuid(); var roles = new Mock<IIdentityRoleMembershipReader<Guid>>();
        roles.Setup(x => x.ReadAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IdentityRoleMembershipSnapshot(true, false, ["Live"]));
        var transformer = new RamshaDynamicClaimsTransformer([
            new IdentityDynamicRoleClaimsContributor<Guid>(roles.Object, Options.Create(new RamshaIdentityDynamicClaimsOptions())),
            new EarlyRoleContributor()]);
        var result = await transformer.TransformAsync(Principal(id.ToString()));
        Assert.False(result.IsInRole("EarlyOld")); Assert.True(result.IsInRole("Live"));
        Assert.True(result.HasClaim("early-other", "preserved"));
    }

    private sealed class EarlyRoleContributor : IRamshaDynamicClaimsContributor
    {
        public Task ContributeAsync(RamshaDynamicClaimsContext context, CancellationToken cancellationToken = default)
        {
            var identity = (ClaimsIdentity)context.Principal.Identity!;
            identity.AddClaim(new Claim(identity.RoleClaimType, "EarlyOld"));
            identity.AddClaim(new Claim("early-other", "preserved"));
            return Task.CompletedTask;
        }
    }

    public sealed class StringUser : RamshaIdentityUser<string> { }
    public sealed class StringRole : RamshaIdentityRole<string> { }

    private sealed class HostTransformation : IClaimsTransformation
    {
        public int Calls { get; private set; }
        public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
        {
            Calls++; var identity = (ClaimsIdentity)principal.Identity!;
            identity.AddClaim(new Claim("host-claim", "kept")); identity.AddClaim(new Claim("roles", "HostAdmin"));
            return Task.FromResult(principal);
        }
    }
}
