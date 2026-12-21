using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Account.Auth.JwtAuth;

namespace Ramsha.Tests;

public class RefreshTokenGeneratorTests
{
    [Fact]
    public void Generate_returns_unique_32_byte_base64_tokens_with_configured_expiration()
    {
        var options = new Mock<IOptionsSnapshot<RamshaRefreshTokenOptions>>();
        options.SetupGet(x => x.Value).Returns(new RamshaRefreshTokenOptions
        {
            Expiration = TimeSpan.FromHours(12)
        });

        var generator = new RefreshTokenGenerator(options.Object);
        var before = DateTime.UtcNow.AddHours(12);
        var first = generator.Generate();
        var second = generator.Generate();
        var after = DateTime.UtcNow.AddHours(12);

        Assert.NotEqual(first.Token, second.Token);
        Assert.Equal(32, Convert.FromBase64String(first.Token).Length);
        Assert.Equal(32, Convert.FromBase64String(second.Token).Length);
        Assert.InRange(first.Expiration, before.AddSeconds(-1), after.AddSeconds(1));
    }
}
