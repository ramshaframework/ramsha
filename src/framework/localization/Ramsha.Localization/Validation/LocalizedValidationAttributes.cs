using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Localization;

namespace Ramsha.Localization;

internal static class LocalizedValidation
{
    internal static ValidationResult Error<TResource>(ValidationContext context, string key, string fallback, params object[] arguments)
    {
        var factory = context.GetService(typeof(IStringLocalizerFactory)) as IStringLocalizerFactory;
        var text = factory?.Create(typeof(TResource))[key, arguments];
        return new ValidationResult(text is { ResourceNotFound: false } ? text.Value : fallback,
            context.MemberName is { } name ? [name] : null);
    }
}

public sealed class LocalizedRequiredAttribute<TResource> : RequiredAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
        => base.IsValid(value) ? ValidationResult.Success : LocalizedValidation.Error<TResource>(context,
            "Validation:Required", FormatErrorMessage(context.DisplayName), context.DisplayName);
}

public sealed class LocalizedEmailAddressAttribute<TResource> : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
        => new EmailAddressAttribute().IsValid(value) ? ValidationResult.Success : LocalizedValidation.Error<TResource>(context,
            "Validation:EmailAddress", new EmailAddressAttribute().FormatErrorMessage(context.DisplayName), context.DisplayName);
}

public sealed class LocalizedStringLengthAttribute<TResource>(int maximumLength) : StringLengthAttribute(maximumLength)
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
        => base.IsValid(value) ? ValidationResult.Success : LocalizedValidation.Error<TResource>(context,
            "Validation:StringLength", FormatErrorMessage(context.DisplayName), context.DisplayName, MaximumLength, MinimumLength);
}

public sealed class LocalizedMinLengthAttribute<TResource>(int length) : MinLengthAttribute(length)
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
        => base.IsValid(value) ? ValidationResult.Success : LocalizedValidation.Error<TResource>(context,
            "Validation:MinLength", FormatErrorMessage(context.DisplayName), context.DisplayName, Length);
}

public sealed class LocalizedMaxLengthAttribute<TResource>(int length) : MaxLengthAttribute(length)
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
        => base.IsValid(value) ? ValidationResult.Success : LocalizedValidation.Error<TResource>(context,
            "Validation:MaxLength", FormatErrorMessage(context.DisplayName), context.DisplayName, Length);
}
