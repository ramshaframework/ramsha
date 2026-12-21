using System.Data;
using System.Globalization;
using Ramsha.Common.Domain;
using Ramsha.Localization;
using Ramsha.Translations.Shared;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Translations.Domain;

/// <summary>
/// Domain manager enforcing invariants for creating, deleting, activating, and defaulting languages.
/// </summary>
public class LanguageManager(ILanguageRepository repository) : RamshaDomainManager
{
    /// <summary>Marks the active language for <paramref name="culture"/> as the sole default culture.</summary>
    public Task<IRamshaResult> SetDefaultByCulture(string culture)
    {
        if (!TranslationCulture.TryNormalize(culture, out var name))
        {
            return Task.FromResult<IRamshaResult>(Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.InvalidCulture));
        }

        return ExecuteAsync<IRamshaResult>(async () =>
        {
            // Validate before touching any existing default flags.
            var target = await repository.FindAsync(x => x.Culture == name);
            if (target is null)
            {
                return NotFound().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.NoLanguageFoundWithThisCulture);
            }

            if (!target.IsActive)
            {
                return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.ActivateTheLanguageFirstToSetItAsDefault);
            }

            var defaults = await repository.GetListAsync(x => x.IsDefault);
            foreach (var language in defaults)
            {
                if (language.Id != target.Id)
                {
                    language.SetDefault(false);
                }
            }

            target.SetDefault(true);
            return Success();
        });
    }

    /// <summary>Activates the language identified by <paramref name="culture"/>.</summary>
    public Task<IRamshaResult> ActivateByCulture(string culture)
        => ChangeActivation(culture, true);

    /// <summary>Deactivates the non-default language identified by <paramref name="culture"/>.</summary>
    public Task<IRamshaResult> DeactivateByCulture(string culture)
        => ChangeActivation(culture, false);

    private Task<IRamshaResult> ChangeActivation(string culture, bool active)
    {
        if (!TranslationCulture.TryNormalize(culture, out var name))
        {
            return Task.FromResult<IRamshaResult>(Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.InvalidCulture));
        }

        return ExecuteAsync<IRamshaResult>(async () =>
        {
            var language = await repository.FindAsync(x => x.Culture == name);
            if (language is null)
            {
                return NotFound().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.NoLanguageFoundWithThisCulture);
            }

            if (!active && language.IsDefault)
            {
                return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.SelectAnotherDefaultLanguageBeforeDeactivatingThisLanguage);
            }

            if (active && !language.IsActive)
            {
                language.Activate();
            }

            if (!active && language.IsActive)
            {
                language.Deactivate();
            }

            return Success();
        });
    }

    /// <summary>Creates a new language entry for <paramref name="culture"/>.</summary>
    public Task<RamshaResult<Language?>> Create(string culture, string? displayName = null)
    {
        if (!TranslationCulture.TryNormalize(culture, out var name))
        {
            return Task.FromResult<RamshaResult<Language?>>(Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.InvalidCulture));
        }

        return ExecuteAsync<RamshaResult<Language?>>(async () =>
        {
            if (await repository.FindAsync(x => x.Culture == name) is not null)
            {
                return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.ThereIsAlreadyALanguageWithThisCulture);
            }

            var language = Language.Create(name, displayName);
            await repository.AddAsync(language);
            return language;
        });
    }

    /// <summary>Deletes a non-default language entry identified by <paramref name="culture"/>.</summary>
    public Task<IRamshaResult> DeleteByCulture(string culture)
    {
        if (!TranslationCulture.TryNormalize(culture, out var name))
        {
            return Task.FromResult<IRamshaResult>(Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.InvalidCulture));
        }

        return ExecuteAsync<IRamshaResult>(async () =>
        {
            var language = await repository.FindAsync(x => x.Culture == name);
            if (language is null)
            {
                return NotFound().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.NoLanguageFoundWithThisCulture);
            }

            if (language.IsDefault)
            {
                return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.SelectAnotherDefaultLanguageBeforeDeletingThisLanguage);
            }

            await repository.DeleteAsync(language);
            return Success();
        });
    }

    internal Task InitializeAsync(RamshaLocalizationOptions options) => ExecuteAsync(async () =>
    {
        if (!TranslationCulture.TryNormalize(options.DefaultLanguage.Culture, out var defaultCulture))
        {
            throw new InvalidOperationException("A non-invariant default language is required.");
        }

        var configured = options.SupportedLanguages.Append(options.DefaultLanguage).ToArray();
        foreach (var info in configured)
        {
            if (!TranslationCulture.TryNormalize(info.Culture, out _))
            {
                throw new InvalidOperationException($"Invalid configured culture: {info.Culture}");
            }
        }

        var languages = await repository.GetListAsync();
        if (languages.Count == 0)
        {
            var seed = CultureInfo.GetCultures(CultureTypes.NeutralCultures)
                .Where(c => c.Name.Length > 0)
                .ToDictionary(c => c.Name, c => Language.Create(c.Name, c.NativeName), StringComparer.OrdinalIgnoreCase);
            foreach (var info in configured)
            {
                var name = CultureInfo.GetCultureInfo(info.Culture).Name;
                if (!seed.TryGetValue(name, out var language))
                {
                    seed[name] = language = Language.Create(name, info.DisplayName);
                }

                language.Activate();
            }

            seed[defaultCulture].SetDefault(true);
            await repository.AddRangeAsync(seed.Values);
        }
        else
        {
            // Repair legacy inactive/missing/multiple defaults without re-enabling
            // every language deliberately disabled by an administrator.
            var selected = languages.FirstOrDefault(l => l.IsDefault && l.IsActive)
                ?? languages.FirstOrDefault(l => string.Equals(l.Culture, defaultCulture, StringComparison.OrdinalIgnoreCase));
            if (selected is null)
            {
                selected = Language.Create(defaultCulture, options.DefaultLanguage.DisplayName, true);
                await repository.AddAsync(selected);
            }

            foreach (var language in languages.Where(l => l.IsDefault && l != selected))
            {
                language.SetDefault(false);
            }

            if (!selected.IsActive)
            {
                selected.Activate();
            }

            selected.SetDefault(true);
        }

        return true;
    });

    private async Task<T> ExecuteAsync<T>(Func<Task<T>> action)
    {
        // Serializable selection/update keeps competing default changes from
        // independently committing two defaults. This operation owns its UoW.
        using var uow = UnitOfWorkManager.Begin(new UnitOfWorkOptions
        {
            IsTransactional = true,
            IsolationLevel = IsolationLevel.Serializable
        }, requiresNew: true);
        try
        {
            var result = await action();
            await uow.CompleteAsync();
            return result;
        }
        catch
        {
            if (!uow.IsCompleted)
            {
                await uow.RollbackAsync();
            }

            throw;
        }
    }
}
