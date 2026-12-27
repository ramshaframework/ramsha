using System.Linq.Expressions;
using Moq;
using Ramsha.Jwt.Domain;

namespace Ramsha.Tests;

public sealed class RefreshTokenHashTests
{
    [Fact]
    public void Hash_is_versioned_sha256_and_never_accepts_its_own_digest_as_a_bearer()
    {
        var hash = RefreshTokenHash.Hash("abc");
        Assert.Equal("sha256:BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD", hash);
        Assert.True(RefreshTokenHash.IsHash(hash));
        var lowercase = RefreshTokenHash.Prefix + hash[RefreshTokenHash.Prefix.Length..].ToLowerInvariant();
        Assert.True(RefreshTokenHash.IsHash(lowercase));
        Assert.True(RefreshTokenHash.Matches(lowercase, "abc"));
        Assert.True(RefreshTokenHash.Matches(hash, "abc"));
        Assert.False(RefreshTokenHash.Matches(hash, hash));
        Assert.False(RefreshTokenHash.Matches(hash, "wrong"));
        Assert.True(RefreshTokenHash.Matches("legacy", "legacy"));
        Assert.False(RefreshTokenHash.Matches("legacy", "different"));
        Assert.Throws<ArgumentException>(() => RefreshTokenHash.Hash(" "));
    }

    [Fact]
    public async Task Default_repository_lookup_prefers_the_digest_and_falls_back_to_legacy_plaintext()
    {
        var repository = new Mock<IRefreshTokenRepository> { CallBase = true };
        var lookups = new List<string>();
        var legacy = new RamshaRefreshToken();
        var hashed = new RamshaRefreshToken();
        repository.Setup(r => r.FindAsync(It.IsAny<Expression<Func<RamshaRefreshToken, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<RamshaRefreshToken, object>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<RamshaRefreshToken, bool>> expression,
                IEnumerable<Expression<Func<RamshaRefreshToken, object>>>? includes, CancellationToken cancellation) =>
            {
                var value = Expression.Lambda<Func<string>>(((BinaryExpression)expression.Body).Right).Compile()();
                lookups.Add(value);
                return Task.FromResult<RamshaRefreshToken?>(value == RefreshTokenHash.Hash("raw") ? hashed : legacy);
            });

        Assert.Same(hashed, await repository.Object.FindByTokenAsync("raw"));
        Assert.Equal(new[] { RefreshTokenHash.Hash("raw") }, lookups);
        lookups.Clear();
        repository.Setup(r => r.FindAsync(It.IsAny<Expression<Func<RamshaRefreshToken, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<RamshaRefreshToken, object>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<RamshaRefreshToken, bool>> expression,
                IEnumerable<Expression<Func<RamshaRefreshToken, object>>>? includes, CancellationToken cancellation) =>
            {
                var value = Expression.Lambda<Func<string>>(((BinaryExpression)expression.Body).Right).Compile()();
                lookups.Add(value);
                return Task.FromResult<RamshaRefreshToken?>(value == "raw" ? legacy : null);
            });
        Assert.Same(legacy, await repository.Object.FindByTokenAsync("raw"));
        Assert.Equal(new[] { RefreshTokenHash.Hash("raw"), "raw" }, lookups);
        lookups.Clear();
        Assert.Null(await repository.Object.FindByTokenAsync(RefreshTokenHash.Hash("raw")));
        Assert.Empty(lookups);
    }
}
