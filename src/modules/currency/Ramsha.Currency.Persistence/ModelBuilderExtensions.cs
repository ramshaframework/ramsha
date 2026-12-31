using Microsoft.EntityFrameworkCore;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Currency.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Persistence
{
    public static class ModelBuilderExtensions
    {
        public static ModelBuilder ConfigureCurrency(this ModelBuilder modelBuilder)
        {

            modelBuilder.Entity<Currency>(entity =>
            {
                entity.ToTable("Currencies");
                entity.HasKey(x => x.Id);


                entity.Property(x => x.Id)
                    .ValueGeneratedNever();

                entity.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
                entity.Property(x => x.Symbol).HasMaxLength(10);
                entity.Property(x => x.DecimalPlaces).IsRequired();
                entity.Property(x => x.Status).HasConversion<int>().IsRequired();
                entity.Property(x => x.IsFunctionalCandidate).IsRequired();

                entity.HasIndex(x => x.Status);
            });

            modelBuilder.Entity<ExchangeRate>(entity =>
            {
                entity.ToTable("ExchangeRates");
                entity.HasKey(x => x.Id);

                entity.Property(x => x.Rate)
                    .HasPrecision(18, 8);
                entity.Property(x => x.EffectiveDate)
                .HasColumnType("date");

                entity.Property(x => x.Notes).HasMaxLength(500);


                entity.HasOne<Currency>().WithMany()
                    .HasForeignKey(x => x.From)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<Currency>().WithMany()
                    .HasForeignKey(x => x.To)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.From, x.To, x.RateType, x.EffectiveDate })
                    .IsUnique()
                    .HasDatabaseName("IX_ExchangeRates_Lookup");

                entity.HasIndex(x => new { x.From, x.To, x.EffectiveDate })
                    .HasDatabaseName("IX_ExchangeRates_Latest");
            });

            modelBuilder.Entity<BaseCurrencySetting>(entity =>
            {
                entity.ToTable("PrimaryCurrencySettings");
                entity.HasKey(x => x.Id);

                entity.Property(x => x.EffectiveFromUtc).IsRequired();
                entity.Property(x => x.EffectiveToUtc);
                entity.Property(x => x.Notes).HasMaxLength(500);


                entity.HasOne<Currency>().WithMany()
                    .HasForeignKey(x => x.Code)
                    .OnDelete(DeleteBehavior.Restrict);

                // one active setting per company
                entity.HasIndex(x => x.OwnerId)
                    .HasFilter("\"EffectiveToUtc\" IS NULL")
                    .IsUnique()
                    .HasDatabaseName("UX_FunctionalCurrencySettings_ActivePerCompany");

                entity.HasIndex(x => new { x.OwnerId, x.EffectiveFromUtc, x.EffectiveToUtc });

            });

            modelBuilder.Entity<ExchangeRateProvider>(entity =>
            {
                entity.ToTable("ExchangeRateProviders");

                entity.HasKey(x => x.Id);
                entity.Property(x => x.Id).ValueGeneratedNever();

                entity.Property(x => x.Code)
                    .HasMaxLength(50)
                    .IsRequired();

                entity.HasIndex(x => x.Code).IsUnique();

                entity.Property(x => x.DisplayName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.Property(x => x.Kind)
                    .HasConversion<string>()
                    .HasMaxLength(30)
                    .IsRequired();

            });


            // modelBuilder.Entity<ProviderCurrency>(entity =>
            // {
            //     entity.ToTable("ProviderCurrencies");
            //     entity.HasKey(x => new { x.ProviderId, x.CurrencyCode });

            //     entity.Property(x => x.ProviderId).IsRequired();

            //     entity.Property(x => x.CurrencyCode)
            //         .HasMaxLength(3)
            //         .IsFixedLength()
            //         .IsRequired();

            //     entity.Property(x => x.Priority).IsRequired();

            //     entity.HasIndex(x => new { x.CurrencyCode, x.Priority });

            //     entity.HasOne<Domain.Currency>()
            //         .WithMany()
            //         .HasForeignKey(x => x.CurrencyCode)
            //         .OnDelete(DeleteBehavior.Restrict);
            // });


            modelBuilder.Entity<RateFetchLog>(entity =>
            {
                entity.ToTable("RateFetchLogs");

                entity.HasKey(x => x.Id);
                entity.Property(x => x.Id).ValueGeneratedNever();

                entity.Property(x => x.Provider)
                    .HasMaxLength(50)
                    .IsRequired();

                entity.Property(x => x.StartedAt).IsRequired();
                entity.Property(x => x.CompletedAt);

                entity.Property(x => x.Outcome)
                    .HasConversion<string>()
                    .HasMaxLength(20)
                    .IsRequired();

                entity.Property(x => x.RatesInserted).IsRequired();
                entity.Property(x => x.RatesSkipped).IsRequired();

                entity.Property(x => x.ErrorMessage).HasMaxLength(2000);

                entity.HasIndex(x => new { x.Provider, x.StartedAt });
            });

            return modelBuilder;
        }

    }
}
