using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Localization;

namespace Ramsha.Localization;

internal static class LocalizedValidation
{
    internal static ValidationResult Error<TResource>(
        ValidationContext context,
        string key,
        string fallback,
        params object[] arguments)
    {
        var factory = context.GetService(typeof(IStringLocalizerFactory)) as IStringLocalizerFactory;
        var text = factory?.Create(typeof(TResource))[key, arguments];
        return new ValidationResult(
            text is { ResourceNotFound: false } ? text.Value : fallback,
            context.MemberName is { } name ? [name] : null);
    }
}

/// <summary>
/// <see cref="RequiredAttribute"/> variant that resolves its error message from <typeparamref name="TResource"/>
/// using the <c>Validation:Required</c> localization key.
/// </summary>
/// <typeparam name="TResource">The localization resource marker type.</typeparam>
public sealed class LocalizedRequiredAttribute<TResource> : RequiredAttribute
{
    /// <inheritdoc />
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
        => base.IsValid(value)
            ? ValidationResult.Success
            : LocalizedValidation.Error<TResource>(
                context,
                "Validation:Required",
                FormatErrorMessage(context.DisplayName),
                context.DisplayName);
}

/// <summary>
/// Email validation attribute that resolves its error message from <typeparamref name="TResource"/>
/// using the <c>Validation:EmailAddress</c> localization key.
/// </summary>
/// <typeparam name="TResource">The localization resource marker type.</typeparam>
public sealed class LocalizedEmailAddressAttribute<TResource> : ValidationAttribute
{
    /// <inheritdoc />
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
        => new EmailAddressAttribute().IsValid(value)
            ? ValidationResult.Success
            : LocalizedValidation.Error<TResource>(
                context,
                "Validation:EmailAddress",
                new EmailAddressAttribute().FormatErrorMessage(context.DisplayName),
                context.DisplayName);
}

/// <summary>
/// <see cref="StringLengthAttribute"/> variant that resolves its error message from <typeparamref name="TResource"/>
/// using the <c>Validation:StringLength</c> localization key.
/// </summary>
/// <typeparam name="TResource">The localization resource marker type.</typeparam>
/// <param name="maximumLength">The maximum allowed string length.</param>
public sealed class LocalizedStringLengthAttribute<TResource>(int maximumLength) : StringLengthAttribute(maximumLength)
{
    /// <inheritdoc />
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
        => base.IsValid(value)
            ? ValidationResult.Success
            : LocalizedValidation.Error<TResource>(
                context,
                "Validation:StringLength",
                FormatErrorMessage(context.DisplayName),
                context.DisplayName,
                MaximumLength,
                MinimumLength);
}

/// <summary>
/// <see cref="MinLengthAttribute"/> variant that resolves its error message from <typeparamref name="TResource"/>
/// using the <c>Validation:MinLength</c> localization key.
/// </summary>
/// <typeparam name="TResource">The localization resource marker type.</typeparam>
/// <param name="length">The minimum required length.</param>
public sealed class LocalizedMinLengthAttribute<TResource>(int length) : MinLengthAttribute(length)
{
    /// <inheritdoc />
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
        => base.IsValid(value)
            ? ValidationResult.Success
            : LocalizedValidation.Error<TResource>(
                context,
                "Validation:MinLength",
                FormatErrorMessage(context.DisplayName),
                context.DisplayName,
                Length);
}

/// <summary>
/// <see cref="MaxLengthAttribute"/> variant that resolves its error message from <typeparamref name="TResource"/>
/// using the <c>Validation:MaxLength</c> localization key.
/// </summary>
/// <typeparam name="TResource">The localization resource marker type.</typeparam>
/// <param name="length">The maximum allowed length.</param>
public sealed class LocalizedMaxLengthAttribute<TResource>(int length) : MaxLengthAttribute(length)
{
    /// <inheritdoc />
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
        => base.IsValid(value)
            ? ValidationResult.Success
            : LocalizedValidation.Error<TResource>(
                context,
                "Validation:MaxLength",
                FormatErrorMessage(context.DisplayName),
                context.DisplayName,
                Length);
}
