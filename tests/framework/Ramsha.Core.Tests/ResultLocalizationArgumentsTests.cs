using System.Globalization;
using System.Text.Json;
using Ramsha.AspNetCore;

namespace Ramsha.Tests;

public class ResultLocalizationArgumentsTests
{
    [Fact]
    public void Factories_and_constructors_accept_arguments_without_removing_legacy_overloads()
    {
        object?[] args = ["item", 2];
        RamshaErrorResult[] errors =
        [
            RamshaResults.Invalid(code: "Key", arguments: args),
            RamshaResults.NotFound(code: "Key", arguments: args),
            RamshaResults.Forbidden(code: "Key", arguments: args),
            RamshaResults.Unauthenticated(code: "Key", arguments: args),
            RamshaResults.InternalError(code: "Key", arguments: args),
            RamshaResults.Error(RamshaResultStatus.Conflict, code: "Key", arguments: args),
            new InvalidError(Code: "Key", arguments: args),
            new NotFoundError(Code: "Key", arguments: args),
            new ForbiddenError(Code: "Key", arguments: args),
            new UnauthenticatedError(Code: "Key", arguments: args),
            new InternalError(Code: "Key", arguments: args),
            new RamshaErrorResult(RamshaResultStatus.Invalid, Code: "Key", arguments: args)
        ];
        Assert.All(errors, error => Assert.Same(args, error.LocalizationArguments));

        // These calls and method groups must continue to compile unambiguously.
        _ = RamshaResults.Invalid();
        _ = RamshaResults.Invalid(null!);
        _ = RamshaResults.Invalid("Key", null);
        _ = RamshaResults.Invalid("Key", null, null);
        _ = new InvalidError();
        _ = new InvalidError(null!, null, null, null);
        _ = new RamshaErrorResult(RamshaResultStatus.Invalid, "Key", null, null, null);
        _ = new RamshaErrorResult<int>(RamshaResultStatus.Invalid, "Key", null, null, null);
        _ = new NamedError("field", null, null);
        _ = new RamshaException();
        _ = new RamshaException(null);
        _ = new RamshaException(null, null);
        _ = new RamshaErrorException(RamshaResultStatus.Invalid, null, null, null, null);
        Func<string, string?, IEnumerable<NamedError>?, InvalidError> factory = RamshaResults.Invalid;
        Assert.Null(factory("Key", null, null).LocalizationArguments);
        var (status, code, message, fields, context) = errors.Last();
        Assert.Equal("Key", code);
        Assert.Null(message);
        Assert.Null(fields);
        Assert.Null(context);
        Assert.Equal(RamshaResultStatus.Invalid, status);
    }

    [Fact]
    public void Arguments_survive_generic_conversion_error_navigation_and_record_cloning()
    {
        var original = RamshaResults.Invalid(code: "Key", arguments: ["product", 12]);
        RamshaResult<int> converted = original;
        var generic = Assert.IsType<RamshaErrorResult<int>>(converted);
        Assert.Same(original.LocalizationArguments, generic.LocalizationArguments);
        Assert.Same(original.LocalizationArguments, generic.Error!.LocalizationArguments);
        Assert.Same(original.LocalizationArguments, (original with { Code = "Other" }).LocalizationArguments);
        var direct = new RamshaErrorResult<int>(RamshaResultStatus.Invalid, Code: "Key", arguments: ["value"]);
        Assert.Equal("value", direct.Error!.LocalizationArguments![0]);
    }

    [Fact]
    public void Template_callback_formats_top_level_and_field_arguments_without_mutating_results()
    {
        var field = new NamedError("quantity", Code: "Field", arguments: [3]);
        var error = RamshaResults.Invalid(code: "Key", errors: [field], arguments: ["product", 12]);
        var localized = error.WithLocalizedMessages(code => code == "Key" ? "Item {0}: {1}" : "Minimum {0}");
        Assert.Equal("Item product: 12", localized.Message);
        Assert.Equal("Minimum 3", localized.Errors!.Single().Message);
        Assert.Null(error.Message);
        Assert.Null(field.Message);
        Assert.Equal(error.Code, localized.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void Blank_messages_format_but_explicit_messages_are_not_templates(string? message)
    {
        var error = RamshaResults.Invalid(code: "Key", message: message, arguments: [42]);
        Assert.Equal("Value 42", error.WithLocalizedMessages(_ => "Value {0}").Message);
        Assert.Equal("explicit {0}", (error with { Message = "explicit {0}" })
            .WithLocalizedMessages(_ => throw new Exception("must not translate")).Message);
    }

    [Fact]
    public void Malformed_or_missing_translations_fall_back_to_code()
    {
        var error = RamshaResults.Invalid(code: "Key{brace}", arguments: [42]);
        Assert.Equal(error.Code, error.WithLocalizedMessages(_ => "Broken {").Message);
        Assert.Equal(error.Code, error.WithLocalizedMessages(_ => "Missing index {1}").Message);
        Assert.Equal(error.Code, error.WithLocalizedMessages(code => code).Message);
        Assert.Equal(error.Code, error.WithLocalizedMessages(_ => null).Message);
    }

    [Fact]
    public void Null_arguments_and_format_specifiers_are_supported()
    {
        var none = RamshaResults.Invalid(code: "Key", arguments: null!);
        Assert.Equal("literal", none.WithLocalizedMessages(_ => "literal").Message);
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var error = RamshaResults.Invalid(code: "Key", arguments: [null, new DateTime(2026, 12, 4), 3]);
            Assert.Equal("Date 2026-12-04; count 3; {}; {literal}", error.WithLocalizedMessages(
                _ => "Date {1:yyyy-MM-dd}; count {2}; {{{0}}}; {{literal}}").Message);
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void Arguments_are_server_only_and_not_traversed_by_json_even_when_cyclic()
    {
        var error = RamshaResults.Invalid(code: "Key", arguments: [new Cyclic()],
            errors: [new NamedError("field", Code: "Field", arguments: [new Cyclic()])]);
        RamshaResult<int> generic = error;
        foreach (var json in new[]
        {
            JsonSerializer.Serialize(error),
            JsonSerializer.Serialize<IRamshaResult>(error),
            JsonSerializer.Serialize<IRamshaErrorResult>(error),
            JsonSerializer.Serialize((RamshaErrorResult<int>)generic),
            JsonSerializer.Serialize<IRamshaResult>(generic)
        })
        {
            Assert.DoesNotContain("LocalizationArguments", json);
            Assert.DoesNotContain("Self", json);
        }
    }

    [Fact]
    public void Added_constructors_do_not_break_concrete_json_deserialization_or_deconstruction()
    {
        Assert.Equal("Key", JsonSerializer.Deserialize<RamshaErrorResult>("{\"Status\":400,\"Code\":\"Key\"}")!.Code);
        Assert.Equal("Key", JsonSerializer.Deserialize<RamshaErrorResult<int>>("{\"Status\":400,\"Code\":\"Key\"}")!.Code);
        Assert.Equal("Key", JsonSerializer.Deserialize<InvalidError>("{\"Code\":\"Key\"}")!.Code);
        Assert.Equal("Key", JsonSerializer.Deserialize<NotFoundError>("{\"Code\":\"Key\"}")!.Code);
        Assert.Equal("Key", JsonSerializer.Deserialize<ForbiddenError>("{\"Code\":\"Key\"}")!.Code);
        Assert.Equal("Key", JsonSerializer.Deserialize<UnauthenticatedError>("{\"Code\":\"Key\"}")!.Code);
        Assert.Equal("Key", JsonSerializer.Deserialize<InternalError>("{\"Code\":\"Key\"}")!.Code);
        var named = JsonSerializer.Deserialize<NamedError>("{\"Key\":\"field\",\"Code\":\"Key\"}")!;
        var (key, message, code) = named;
        Assert.Equal("field", key);
        Assert.Equal("Key", code);
        Assert.Null(message);
    }

    [Fact]
    public void Exceptions_defer_formatting_and_preserve_arguments_and_legacy_status_code_fallback()
    {
        var inner = new Exception("inner");
        var exception = new RamshaErrorException(RamshaResultStatus.Conflict, code: "Conflict.Key",
            arguments: ["item"], innerException: inner);
        var result = exception.ToKnownError();
        Assert.Equal("Conflict.Key", result.Code);
        Assert.Null(result.Message);
        Assert.Same(exception.LocalizationArguments, result.LocalizationArguments);
        Assert.Same(inner, exception.InnerException);
        Assert.Equal("Conflict for item", result.WithLocalizedMessages(_ => "Conflict for {0}").Message);
        Assert.Equal("Conflict", new RamshaErrorException(RamshaResultStatus.Conflict).ToResult().Code);
        Assert.Equal("explicit", new RamshaErrorException(RamshaResultStatus.Invalid,
            message: "explicit", code: "Key", arguments: [42]).ToResult().Message);
        var codedBase = new RamshaException(code: "Base.Key", arguments: [7]);
        Assert.Equal("Base 7", codedBase.ToKnownError().WithLocalizedMessages(_ => "Base {0}").Message);
        Assert.Equal(RamshaResultStatus.InternalError, codedBase.ToKnownError().Status);
        Assert.Null(new RamshaException("private legacy message").ToKnownError().Message);
        var baseDefault = new RamshaException(arguments: [7]).ToKnownError();
        Assert.Equal(RamshaErrorsCodes.INTERNAL_ERROR, baseDefault.Code);
        Assert.Equal(7, baseDefault.LocalizationArguments![0]);
    }

    [Fact]
    public void Existing_custom_interface_implementations_do_not_need_to_implement_arguments()
    {
        IRamshaErrorResult legacy = new LegacyError();
        Assert.Null(legacy.LocalizationArguments);
        Assert.Equal("translated", legacy.WithLocalizedMessages(_ => "translated").Message);
    }

    private sealed class Cyclic { public Cyclic Self => this; }
    private sealed class LegacyError : IRamshaErrorResult
    {
        public RamshaResultStatus Status => RamshaResultStatus.Invalid;
        public string Code => "Key";
        public string? Message => null;
        public IEnumerable<NamedError>? Errors => null;
        public RamshaErrorContext? Context => null;
        public bool Succeeded => false;
        public RamshaErrorResult? Error => null;
    }
}
