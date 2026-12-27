using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Ramsha.EntityFrameworkCore;
using Ramsha.Jwt.Domain;


namespace Ramsha.Jwt.Persistence;

/// <summary>
/// EF Core implementation of <see cref="IRefreshTokenRepository"/>.
/// </summary>
public class EFCoreRefreshTokenRepository : EFCoreRepository<IJwtDbContext, RamshaRefreshToken, long>, IRefreshTokenRepository
{
    /// <inheritdoc />
    public override Task<RamshaRefreshToken?> FindAsync(
        Expression<Func<RamshaRefreshToken, bool>> expression,
        IEnumerable<Expression<Func<RamshaRefreshToken, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        if (TryGetTokenValue(expression, out var token))
        {
            return FindTokenAsync(token!, includes, true, cancellationToken);
        }

        return base.FindAsync(expression, includes, cancellationToken);
    }

    /// <inheritdoc />
    public override Task<RamshaRefreshToken?> ReadOnlyAsync(
        Expression<Func<RamshaRefreshToken, bool>> criteria,
        IEnumerable<Expression<Func<RamshaRefreshToken, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        if (TryGetTokenValue(criteria, out var token))
        {
            return FindTokenAsync(token!, includes, false, cancellationToken);
        }

        return base.ReadOnlyAsync(criteria, includes, cancellationToken);
    }

    /// <inheritdoc />
    public Task<RamshaRefreshToken?> FindByTokenAsync(string token, CancellationToken cancellationToken = default)
        => FindTokenAsync(token, null, true, cancellationToken);

    private Task<RamshaRefreshToken?> FindTokenAsync(
        string token, IEnumerable<Expression<Func<RamshaRefreshToken, object>>>? includes, bool tracking, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(token) || RefreshTokenHash.IsHash(token))
        {
            return Task.FromResult<RamshaRefreshToken?>(null);
        }

        var hash = RefreshTokenHash.Hash(token);
        return UnitOfWork(async () =>
        {
            var db = await GetDbContextAsync();
            IQueryable<RamshaRefreshToken> query = db.RefreshTokens;
            if (!tracking)
            {
                query = query.AsNoTrackingWithIdentityResolution();
            }
            if (includes is not null)
            {
                query = query.Include(includes);
            }

            var hashed = await query.FirstOrDefaultAsync(x => x.Token == hash, cancellationToken);
            return hashed ?? await query.FirstOrDefaultAsync(x => x.Token == token, cancellationToken);
        });
    }

    private static bool TryGetTokenValue(Expression<Func<RamshaRefreshToken, bool>> expression, out string? token)
    {
        token = null;
        if (expression.Body is not BinaryExpression { NodeType: ExpressionType.Equal } comparison)
        {
            return false;
        }

        var member = comparison.Left as MemberExpression;
        var value = comparison.Right;
        if (member?.Member.Name != nameof(RamshaRefreshToken.Token) || member.Expression != expression.Parameters[0])
        {
            member = comparison.Right as MemberExpression;
            value = comparison.Left;
        }

        if (member?.Member.Name != nameof(RamshaRefreshToken.Token) || member.Expression != expression.Parameters[0])
        {
            return false;
        }

        if (value is ConstantExpression constant && constant.Value is string literal)
        {
            token = literal;
            return true;
        }

        if (value is MemberExpression && !ContainsParameter(value, expression.Parameters[0]))
        {
            token = Expression.Lambda<Func<string?>>(value).Compile()();
            return token is not null;
        }

        return false;
    }

    private static bool ContainsParameter(Expression expression, ParameterExpression parameter)
    {
        if (ReferenceEquals(expression, parameter)) return true;
        if (expression is MemberExpression member) return member.Expression is not null && ContainsParameter(member.Expression, parameter);
        if (expression is UnaryExpression unary) return ContainsParameter(unary.Operand, parameter);
        return false;
    }

    /// <inheritdoc />
    public async Task<List<RamshaRefreshToken>> GetAllActiveForUser(string userId)
    {
        return await UnitOfWork(async () =>
        {
            var dbContext = await GetDbContextAsync();
            return await dbContext.RefreshTokens
                .Where(x => x.UserId == userId && x.RevokedOn == null && x.ExpiresOn > DateTime.UtcNow)
                .ToListAsync();
        });
    }

    /// <inheritdoc />
    public async Task<int> UpgradeLegacyTokensAsync(int batchSize, CancellationToken cancellationToken = default)
    {
        if (batchSize <= 0) throw new ArgumentOutOfRangeException(nameof(batchSize));
        cancellationToken.ThrowIfCancellationRequested();
        return await UnitOfWork(async () =>
        {
            var db = await GetDbContextAsync();
            var candidates = await db.RefreshTokens
                .Where(x => !x.Token.StartsWith(RefreshTokenHash.Prefix))
                .OrderBy(x => x.Id).Take(batchSize).ToListAsync(cancellationToken);
            var changed = 0;
            foreach (var candidate in candidates)
            {
                if (candidate.UpgradeLegacyToken(candidate.Token))
                {
                    db.Entry(candidate).Property(x => x.Token).IsModified = true;
                    changed++;
                }
            }

            if (changed > 0) await db.SaveChangesAsync(cancellationToken);
            return changed;
        });
    }

    /// <inheritdoc />
    public async Task<int> CleanupAsync(DateTime cutoff, int batchSize, CancellationToken cancellationToken = default)
    {
        if (batchSize <= 0) throw new ArgumentOutOfRangeException(nameof(batchSize));
        cancellationToken.ThrowIfCancellationRequested();
        return await UnitOfWork(async () =>
        {
            var db = await GetDbContextAsync();
            var expired = await db.RefreshTokens
                .Where(x => x.ExpiresOn <= cutoff || x.RevokedOn != null && x.RevokedOn <= cutoff)
                .OrderBy(x => x.Id).Take(batchSize).ToListAsync(cancellationToken);
            if (expired.Count == 0) return 0;
            db.RemoveRange(expired);
            await db.SaveChangesAsync(cancellationToken);
            return expired.Count;
        });
    }

    /// <inheritdoc />
    public async Task RevokeAsync(RamshaRefreshToken token, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(token);
        cancellationToken.ThrowIfCancellationRequested();
        await UnitOfWork(async () =>
        {
            var dbContext = await GetDbContextAsync();
            var entry = dbContext.Entry(token);
            if (entry.State == EntityState.Detached)
            {
                if (token.Id == 0)
                {
                    return;
                }

                var tracked = dbContext.RefreshTokens.Local.FirstOrDefault(x => x.Id == token.Id);
                entry = tracked is null ? dbContext.RefreshTokens.Attach(token) : dbContext.Entry(tracked);
            }

            var current = entry.Entity;
            if (current.IsRevoked)
            {
                if (!ReferenceEquals(token, current))
                {
                    token.RevokeAt(current.RevokedOn);
                }
                return;
            }

            if (current.UpgradeLegacyToken(current.Token))
            {
                entry.Property(x => x.Token).IsModified = true;
            }

            var revokedOn = DateTime.UtcNow;
            entry.Property(x => x.RevokedOn).CurrentValue = revokedOn;
            entry.Property(x => x.RevokedOn).IsModified = true;
            if (!ReferenceEquals(token, current))
            {
                token.RevokeAt(current.RevokedOn);
            }
        });
    }

    /// <inheritdoc />
    public async Task<bool> RotateAsync(
        RamshaRefreshToken current, RamshaRefreshToken replacement, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(replacement);
        cancellationToken.ThrowIfCancellationRequested();

        return await TransactionalUnitOfWork(async () =>
        {
            var dbContext = await GetDbContextAsync();
            var entry = dbContext.Entry(current);
            if (entry.State == EntityState.Detached)
            {
                if (current.Id == 0)
                {
                    return false;
                }

                var tracked = dbContext.RefreshTokens.Local.FirstOrDefault(x => x.Id == current.Id);
                entry = tracked is null ? dbContext.RefreshTokens.Attach(current) : dbContext.Entry(tracked);
            }

            var token = entry.Entity;
            if (!token.IsActive)
            {
                return false;
            }

            if (ReferenceEquals(token, replacement) || replacement.UserId != token.UserId || token.Matches(replacement.Token))
            {
                throw new ArgumentException("A replacement must belong to the same user and have a different token.", nameof(replacement));
            }

            var transaction = dbContext.Database.CurrentTransaction;
            var ownsTransaction = transaction is null;
            if (ownsTransaction)
            {
                if (!dbContext.Database.IsRelational())
                {
                    throw new NotSupportedException("Atomic refresh token rotation requires a relational database transaction.");
                }

                transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            }

            var revokedOn = entry.Property(x => x.RevokedOn);
            var storedToken = entry.Property(x => x.Token);
            var original = revokedOn.OriginalValue;
            var originalToken = storedToken.OriginalValue;
            try
            {
                if (token.UpgradeLegacyToken(token.Token))
                {
                    storedToken.IsModified = true;
                }

                if (entry.State == EntityState.Added)
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                }

                revokedOn.CurrentValue = DateTime.UtcNow;
                revokedOn.IsModified = true;
                try
                {
                    // The concurrency token makes this UPDATE conditional on the old value.
                    // Do not insert the replacement until the old token has actually been consumed.
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(x => ReferenceEquals(x.Entity, token)))
                {
                    ResetRevocation();
                    if (ownsTransaction)
                    {
                        await transaction!.RollbackAsync(CancellationToken.None);
                    }

                    return false;
                }

                await dbContext.RefreshTokens.AddAsync(replacement, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                if (ownsTransaction)
                {
                    await transaction!.CommitAsync(cancellationToken);
                }

                return true;
            }
            catch
            {
                if (dbContext.Entry(replacement).State != EntityState.Detached)
                {
                    dbContext.Entry(replacement).State = EntityState.Detached;
                }

                ResetRevocation();
                if (ownsTransaction)
                {
                    await transaction!.RollbackAsync(CancellationToken.None);
                }
                else if (transaction is not null)
                {
                    if (UnitOfWorkManager.Current is { } unitOfWork && unitOfWork.Options?.IsTransactional == true)
                    {
                        await unitOfWork.RollbackAsync(CancellationToken.None);
                    }
                    else
                    {
                        await transaction.RollbackAsync(CancellationToken.None);
                    }
                }

                throw;
            }
            finally
            {
                if (ownsTransaction)
                {
                    await transaction!.DisposeAsync();
                }
            }

            void ResetRevocation()
            {
                revokedOn.CurrentValue = original;
                revokedOn.OriginalValue = original;
                revokedOn.IsModified = false;
                storedToken.CurrentValue = originalToken;
                storedToken.OriginalValue = originalToken;
                storedToken.IsModified = false;
                entry.State = EntityState.Detached;
            }
        });
    }
}
