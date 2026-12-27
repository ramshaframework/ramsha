using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Security.Claims;

namespace Ramsha.Tests;

[CollectionDefinition("AuthenticatedPermissionChecks", DisableParallelization = true)]
public sealed class AuthenticatedPermissionChecksCollection { }

[Collection("AuthenticatedPermissionChecks")]
public sealed class FrameworkPermissionCheckerTests
{
    [Fact]
    public async Task Ambient_overload_uses_injected_principal_and_missing_accessor_fails_closed()
    {
        using var fixture = new Fixture();
        var accessor = new Mock<IPrincipalAccessor>();
        accessor.SetupGet(a => a.Principal).Returns(Actor("alice"));
        var checker = new PermissionChecker(fixture.Providers, fixture.Definitions.Object, accessor.Object);
        Assert.True(await checker.IsAssignedAsync("Orders"));
        Assert.False(await new PermissionChecker(fixture.Providers, fixture.Definitions.Object).IsAssignedAsync("Orders"));
    }

    [Fact]
    public async Task Anonymous_principals_cannot_use_known_user_grants_even_through_the_direct_U_resolver()
    {
        using var fixture = new Fixture();
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "alice")]));
        Assert.False(await fixture.Checker.IsAssignedAsync(anonymous, "Orders"));
        Assert.Equal(PermissionStatus.None, await new UserPermissionValueResolver(fixture.Store.Object)
            .ResolveAsync(new(new PermissionDefinition { Name = "Orders" }, anonymous)));
        fixture.Store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Unauthenticated_identities_cannot_shadow_authenticated_user_and_roles()
    {
        using var fixture = new Fixture();
        var principal = new ClaimsPrincipal([
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "forged"), new Claim(ClaimTypes.Role, "Admin")]),
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "alice")], "test")]);
        Assert.True(await fixture.Checker.IsAssignedAsync(principal, "Orders"));
        fixture.Store.Verify(s => s.IsAssignedAsync("Orders", "U", "alice"), Times.Once);
        fixture.Store.Verify(s => s.IsAssignedAsync(It.IsAny<string>(), "U", "forged"), Times.Never);
    }

    [Fact]
    public async Task Conflicting_authenticated_user_ids_fail_closed()
    {
        using var fixture = new Fixture();
        var principal = Actor("alice"); principal.AddIdentity(Actor("bob").Identity as ClaimsIdentity ?? throw new InvalidOperationException());
        Assert.False(await fixture.Checker.IsAssignedAsync(principal, "Orders"));
        fixture.Store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Configured_user_id_claim_is_used_consistently_by_checker_and_U_resolver()
    {
        var previous = RamshaClaimsTypes.UserId;
        try
        {
            RamshaClaimsTypes.UserId = "sub";
            using var fixture = new Fixture();
            var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "alice")], "test"));
            Assert.True(await fixture.Checker.IsAssignedAsync(principal, "Orders"));
            Assert.Equal(PermissionStatus.Allow, await new UserPermissionValueResolver(fixture.Store.Object)
                .ResolveAsync(new(new PermissionDefinition { Name = "Orders" }, principal)));
            Assert.False(await fixture.Checker.IsAssignedAsync(Actor("alice"), "Orders"));
        }
        finally { RamshaClaimsTypes.UserId = previous; }
    }

    [Fact]
    public void Repeated_resolver_types_are_deduplicated_before_provider_name_validation()
    {
        var options = new RamshaPermissionOptions();
        options.ValueResolvers.Add<UserPermissionValueResolver>();
        options.ValueResolvers.Add<UserPermissionValueResolver>();
        using var services = new ServiceCollection().AddSingleton(Mock.Of<IPermissionStore>())
            .AddTransient<UserPermissionValueResolver>().BuildServiceProvider();
        var manager = new PermissionProviderResolversManager(services, Options.Create(options));
        Assert.Single(manager.PermissionResolvers);
    }

    [Fact]
    public async Task Providers_receive_only_authenticated_identities_and_Deny_still_overrides_Allow()
    {
        var resolver = new Mock<IPermissionValueResolver>();
        resolver.Setup(r => r.GetProviderName()).Returns("Deny");
        resolver.Setup(r => r.ResolveAsync(It.IsAny<PermissionResolveContext>()))
            .ReturnsAsync((PermissionResolveContext context) =>
            {
                Assert.All(context.Principal!.Identities, i => Assert.True(i.IsAuthenticated));
                return PermissionStatus.Deny;
            });
        using var fixture = new Fixture(resolver.Object);
        Assert.False(await fixture.Checker.IsAssignedAsync(Actor("alice"), "Orders"));
        fixture.Store.Verify(s => s.IsAssignedAsync("Orders", "U", "alice"), Times.Once);
        fixture.Definition.Providers = ["U"];
        Assert.True(await fixture.Checker.IsAssignedAsync(Actor("alice"), "Orders"));
    }

    private static ClaimsPrincipal Actor(string id)
        => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], "test"));

    private sealed class Fixture : IDisposable
    {
        private readonly ServiceProvider services;
        public Mock<IPermissionStore> Store { get; } = new();
        public Mock<IPermissionDefinitionStore> Definitions { get; } = new();
        public PermissionDefinition Definition { get; } = new() { Name = "Orders" };
        public PermissionProviderResolversManager Providers { get; }
        public PermissionChecker Checker => new(Providers, Definitions.Object);
        public Fixture(IPermissionValueResolver? extra = null)
        {
            Store.Setup(s => s.IsAssignedAsync("Orders", "U", "alice")).ReturnsAsync(true);
            Definitions.Setup(d => d.GetPermissionAsync("Orders")).ReturnsAsync(Definition);
            var registrations = new ServiceCollection().AddSingleton(Store.Object).AddTransient<UserPermissionValueResolver>();
            var options = new RamshaPermissionOptions(); options.ValueResolvers.Add<UserPermissionValueResolver>();
            if (extra is not null) { registrations.AddSingleton(extra); options.ValueResolvers.Add(typeof(IPermissionValueResolver)); }
            services = registrations.BuildServiceProvider();
            Providers = new(services, Options.Create(options));
        }
        public void Dispose() => services.Dispose();
    }
}
