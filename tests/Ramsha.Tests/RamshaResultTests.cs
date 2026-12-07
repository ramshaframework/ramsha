using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ramsha.AspNetCore;
using Ramsha.AspNetCore.Mvc;

namespace Ramsha.Tests;

public class RamshaResultTests
{
    [Fact]
    public void Errors_serialize_without_reference_handling_and_remain_navigable()
    {
        var original = RamshaResults.Forbidden("Denied");
        RamshaResult<int> generic = original;
        Assert.Same(original, original.Error);
        Assert.Equal(original.Code, generic.Error!.Code);
        Assert.Equal(RamshaResultStatus.Forbidden, original.Status);
        Assert.False(original.Succeeded);
        Assert.False(generic.Succeeded);
        AssertJson(JsonSerializer.Serialize(original));
        AssertJson(JsonSerializer.Serialize((RamshaErrorResult<int>)generic));
        AssertJson(JsonSerializer.Serialize<IRamshaResult>(original));
        AssertJson(JsonSerializer.Serialize<IRamshaResult>(generic));
        AssertJson(JsonSerializer.Serialize<IRamshaErrorResult>(original));
        AssertJson(JsonSerializer.Serialize<IRamshaErrorResult>((IRamshaErrorResult)generic));
        Assert.Contains("Denied", original.ToString());
        Assert.Contains("Denied", generic.ToString());

        static void AssertJson(string json)
        {
            using var document = JsonDocument.Parse(json);
            Assert.Equal("Denied", document.RootElement.GetProperty("Code").GetString());
            Assert.False(document.RootElement.GetProperty("Succeeded").GetBoolean());
            Assert.False(document.RootElement.TryGetProperty("Error", out _));
        }
    }

    [Theory]
    [InlineData(0, false, 500)]
    [InlineData(1, false, 500)]
    [InlineData(200, true, 200)]
    [InlineData(302, true, 302)]
    [InlineData(403, false, 403)]
    [InlineData(999, false, 500)]
    [InlineData(2000, true, 200)]
    public void Status_mapping_keeps_domain_status_and_validates_transport(int status, bool succeeded, int httpStatus)
    {
        var result = new RamshaResult((RamshaResultStatus)status);
        Assert.Equal(succeeded, result.Succeeded);
        Assert.Equal(httpStatus, result.GetHttpStatusCode());
        Assert.Equal(status, (int)result.Status);
        var error = new RamshaErrorResult((RamshaResultStatus)status);
        Assert.False(error.Succeeded);
        Assert.Equal(status is >= 400 and <= 599 ? status : 500, error.GetHttpStatusCode());
    }

    [Fact]
    public void Error_factory_accepts_network_errors_but_rejects_success_statuses()
    {
        Assert.False(RamshaResults.Error(RamshaResultStatus.NetworkError).Succeeded);
        Assert.False(RamshaResults.Error(RamshaResultStatus.Error).Succeeded);
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = RamshaResults.Error(RamshaResultStatus.OK); });
        RamshaResult<int> missing = (RamshaErrorResult?)null;
        Assert.False(missing.Succeeded);
        Assert.Equal(RamshaResultStatus.Unknown, missing.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void Blank_messages_use_code_without_mutating_original(string? message)
    {
        var original = new RamshaErrorResult(RamshaResultStatus.Invalid, "Invalid", message,
            [new("name", message, "Required"), new("age", "explicit", "Range")]);
        var localized = original.WithLocalizedMessages(code => "translated:" + code);
        Assert.Equal("translated:Invalid", localized.Message);
        Assert.Equal("translated:Required", localized.Errors!.First().Message);
        Assert.Equal("explicit", localized.Errors!.Last().Message);
        Assert.Equal(message, original.Message);
        Assert.Equal(message, original.Errors!.First().Message);
    }

    [Fact]
    public void Explicit_messages_are_unchanged_and_missing_translation_uses_code()
    {
        var error = RamshaResults.Invalid("Invalid", " custom message ");
        Assert.Equal(error.Message, error.WithLocalizedMessages(_ => throw new Exception()).Message);
        Assert.Equal("Missing", RamshaResults.Invalid("Missing").WithLocalizedMessages(_ => null).Message);
        Assert.Equal("Missing", RamshaResults.Invalid("Missing").WithLocalizedMessages(_ => " ").Message);
    }

    [Fact]
    public void Localizer_uses_configured_resource_and_current_ui_culture()
    {
        var factory = new Mock<IStringLocalizerFactory>();
        var strings = new Mock<IStringLocalizer>();
        strings.Setup(s => s["Denied"]).Returns(() => new LocalizedString("Denied", CultureInfo.CurrentUICulture.Name));
        strings.Setup(s => s["Missing"]).Returns(new LocalizedString("Missing", "Missing", resourceNotFound: true));
        strings.Setup(s => s["Blank"]).Returns(new LocalizedString("Blank", " "));
        factory.Setup(f => f.Create(typeof(ErrorResource))).Returns(strings.Object);
        var services = new ServiceCollection();
        services.AddRamshaResultLocalization(options => options.ResourceType = typeof(ErrorResource));
        services.AddSingleton(factory.Object);
        using var provider = services.BuildServiceProvider();
        var localizer = provider.GetRequiredService<IRamshaErrorLocalizer>();
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            var error = RamshaResults.Forbidden("Denied");
            foreach (var culture in new[] { "ar", "en" })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                Assert.Equal(culture, localizer.Localize(error).Message);
            }
            Assert.Null(error.Message);
            Assert.Equal("Missing", localizer.Localize(RamshaResults.Invalid("Missing")).Message);
            Assert.Equal("Blank", localizer.Localize(RamshaResults.Invalid("Blank")).Message);
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Fact]
    public void Missing_resource_and_unavailable_translation_store_do_not_replace_original_error()
    {
        var services = new ServiceCollection();
        services.AddRamshaResultLocalization();
        using (var provider = services.BuildServiceProvider())
            Assert.Equal("Denied", provider.GetRequiredService<IRamshaErrorLocalizer>().Localize(RamshaResults.Forbidden("Denied")).Message);

        var factory = new Mock<IStringLocalizerFactory>();
        factory.Setup(f => f.Create(typeof(ErrorResource))).Throws(new InvalidOperationException("store unavailable"));
        services.Configure<RamshaErrorLocalizationOptions>(o => o.ResourceType = typeof(ErrorResource));
        services.AddSingleton(factory.Object);
        using var configured = services.BuildServiceProvider();
        Assert.Equal("Denied", configured.GetRequiredService<IRamshaErrorLocalizer>().Localize(RamshaResults.Forbidden("Denied")).Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mvc_wraps_generic_and_regular_errors_with_same_localized_sanitized_payload(bool generic)
    {
        var services = new ServiceCollection().AddSingleton<IRamshaErrorLocalizer>(new TestErrorLocalizer());
        using var provider = services.BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = provider };
        var original = new RamshaErrorResult(RamshaResultStatus.Invalid, "Invalid", Context: new(Source: new Cyclic()));
        IRamshaResult result = generic ? (RamshaResult<int>)original : original;
        var action = new RamshaActionResult(result, context);
        Assert.Equal(400, action.StatusCode);
        var payload = Assert.IsType<RamshaActionResultError>(action.Value);
        Assert.Equal("translated:Invalid", payload.Message);
        Assert.Null(payload.Context!.Source);
        Assert.DoesNotContain("Error\"", JsonSerializer.Serialize(payload));
        Assert.Null(original.Message);
    }

    [Fact]
    public void Mvc_success_still_unwraps_value_and_preserves_paging_headers()
    {
        var value = new[] { 1, 2 };
        var action = new RamshaActionResult(RamshaResults.Success(value), new DefaultHttpContext());
        Assert.Same(value, action.Value);
        Assert.Equal(200, action.StatusCode);
        var context = new DefaultHttpContext();
        var page = RamshaResults.Paged(new List<int> { 1, 2 }, new(10, 2, 1));
        var paged = new RamshaActionResult(page, context);
        Assert.Same(page.Value, paged.Value);
        using var header = JsonDocument.Parse(context.Response.Headers["PagedInfo"].ToString());
        Assert.Equal(10, header.RootElement.GetProperty("total").GetInt32());
        Assert.Equal("PagedInfo", context.Response.Headers["Access-Control-Expose-Headers"].ToString());
    }

    [Fact]
    public async Task Exception_handler_localizes_blank_messages_without_self_cycle()
    {
        using var provider = new ServiceCollection().AddSingleton<IRamshaErrorLocalizer>(new TestErrorLocalizer()).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = provider };
        http.Response.Body = new MemoryStream();
        var handler = new RamshaGlobalExceptionHandler(NullLogger<RamshaGlobalExceptionHandler>.Instance);
        Assert.True(await handler.TryHandleAsync(http, new RamshaErrorException(RamshaResultStatus.Forbidden), default));
        http.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(http.Response.Body);
        Assert.Equal(403, http.Response.StatusCode);
        Assert.Equal("translated:Forbidden", document.RootElement.GetProperty("Message").GetString());
        Assert.False(document.RootElement.TryGetProperty("Error", out _));
        Assert.Equal("explicit", new RamshaErrorException(RamshaResultStatus.Forbidden, "explicit").ToResult().Message);
    }

    private sealed class ErrorResource;
    private sealed class Cyclic { public Cyclic Self => this; }
    private sealed class TestErrorLocalizer : IRamshaErrorLocalizer
    {
        public RamshaErrorResult Localize(IRamshaErrorResult error) => error.WithLocalizedMessages(code => "translated:" + code);
    }
}
