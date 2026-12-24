using System.Security.Cryptography;
using System.Text;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ekipzen.Infrastructure.Identity;

/// <summary>
/// Oturum kayıtları. Kapatma ve yenileme tek SQL cümlesiyle yapılır; aynı token'la aynı anda
/// gelen iki istekten yalnız biri yenileyebilir.
/// </summary>
public sealed class SessionStore(
    PlatformDbContext db,
    IOptions<JwtOptions> options,
    TimeProvider clock,
    ILogger<SessionStore> logger)
{
    private const int TokenBytes = 32;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Yeni oturum açar ve ham yenileme token'ını döner. Ham hali başka hiçbir yerde kalmaz.</summary>
    public async Task<string> StartAsync(string userId, CancellationToken cancellationToken)
    {
        var now = Now;
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.ExpiresAtUtc <= now)
            .ExecuteDeleteAsync(cancellationToken);

        return await AddTokenAsync(userId, Guid.NewGuid(), cancellationToken);
    }

    /// <summary>Token'ı yenisiyle değiştirir. Geçersiz, süresi dolmuş ya da kullanılmış token'da <c>null</c> döner.</summary>
    public async Task<(string UserId, string RefreshToken)?> RotateAsync(
        string refreshToken, CancellationToken cancellationToken)
    {
        var stored = await FindAsync(refreshToken, cancellationToken);
        if (stored is null || stored.ExpiresAtUtc <= Now)
        {
            return null;
        }

        // Aynı anda gelen ikinci istek bu işlem bitene kadar bekler; böylece aşağıdaki kapatma
        // birincinin aldığı yeni token'ı da kapsar.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        if (await RevokeAsync(db.RefreshTokens.Where(t => t.Id == stored.Id), cancellationToken) == 0)
        {
            await RevokeAsync(db.RefreshTokens.Where(t => t.SessionId == stored.SessionId), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogWarning(
                "Kullanılmış yenileme token'ı yeniden geldi, oturum kapatıldı. Kişi={UserId} Oturum={SessionId}",
                stored.UserId, stored.SessionId);
            return null;
        }

        var next = await AddTokenAsync(stored.UserId, stored.SessionId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (stored.UserId, next);
    }

    public async Task EndAsync(string refreshToken, CancellationToken cancellationToken)
    {
        if (await FindAsync(refreshToken, cancellationToken) is { } stored)
        {
            await RevokeAsync(db.RefreshTokens.Where(t => t.SessionId == stored.SessionId), cancellationToken);
        }
    }

    public Task EndAllAsync(string userId, CancellationToken cancellationToken) =>
        RevokeAsync(db.RefreshTokens.Where(t => t.UserId == userId), cancellationToken);

    /// <summary>
    /// Onaltılık yazım bilerek: veritabanı büyük küçük harf ayırmaz, base64'te farklı iki özet
    /// aynı sayılabilirdi.
    /// </summary>
    internal static string Hash(string refreshToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));

    private Task<RefreshToken?> FindAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var hash = Hash(refreshToken);
        return db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
    }

    private Task<int> RevokeAsync(IQueryable<RefreshToken> tokens, CancellationToken cancellationToken)
    {
        var now = Now;
        return tokens.Where(t => t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAtUtc, now), cancellationToken);
    }

    private async Task<string> AddTokenAsync(string userId, Guid sessionId, CancellationToken cancellationToken)
    {
        var raw = Convert.ToHexString(RandomNumberGenerator.GetBytes(TokenBytes));
        var now = Now;

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            SessionId = sessionId,
            TokenHash = Hash(raw),
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddDays(options.Value.RefreshTokenDays),
        });
        await db.SaveChangesAsync(cancellationToken);
        return raw;
    }
}
