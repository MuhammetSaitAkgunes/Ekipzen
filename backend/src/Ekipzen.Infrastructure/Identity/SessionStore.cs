using System.Security.Cryptography;
using System.Text;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ekipzen.Infrastructure.Identity;

/// <summary>
/// Oturum kayıtları. Oturum açan ya da yenileyen her işlem önce kişi satırını kilitler, sonra
/// oturum kayıtlarına dokunur. Sıra her yerde aynı olduğu için aynı kişinin istekleri birbirini
/// bekler ama kilitlenip kalmaz.
/// </summary>
public sealed class SessionStore(
    PlatformDbContext db,
    IOptions<JwtOptions> options,
    TimeProvider clock,
    ILogger<SessionStore> logger)
{
    private const int TokenBytes = 32;
    private readonly JwtOptions _options = options.Value;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Yeni oturum açar ve ham yenileme token'ını döner. Ham hali başka hiçbir yerde kalmaz.</summary>
    /// <remarks>Kişi satırını kilitlemiş bir işlemin içinde çağrılır (<see cref="PasswordVerifier"/>).</remarks>
    public async Task<string> StartAsync(string userId, CancellationToken cancellationToken)
    {
        // Yalnız ömrü bitmiş oturumlar silinir: süresi dolan token'ın kaydı, ikinci kez
        // kullanıldığını anlamak için oturumu yaşadıkça gerekir.
        var now = Now;
        var oldestLiveStart = now.AddDays(-_options.MaxSessionDays);
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.SessionStartedAtUtc <= oldestLiveStart)
            .ExecuteDeleteAsync(cancellationToken);

        return await AddTokenAsync(userId, Guid.NewGuid(), now, cancellationToken);
    }

    /// <summary>
    /// Token'ı yenisiyle değiştirir. Süresi dolmuş ya da kullanılmış token oturumunu kapatır ve
    /// <c>null</c> döner.
    /// </summary>
    public async Task<(string UserId, string RefreshToken)?> RotateAsync(
        string refreshToken, CancellationToken cancellationToken)
    {
        var stored = await FindAsync(refreshToken, cancellationToken);
        if (stored is null)
        {
            return null;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockUserAsync(stored.UserId, cancellationToken);

        if (stored.ExpiresAtUtc <= Now
            || await RevokeAsync(db.RefreshTokens.Where(t => t.Id == stored.Id), cancellationToken) == 0)
        {
            await RevokeAsync(db.RefreshTokens.Where(t => t.SessionId == stored.SessionId), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogWarning(
                "Süresi dolmuş ya da kullanılmış yenileme token'ı geldi, oturum kapatıldı. Kişi={UserId} Oturum={SessionId}",
                stored.UserId, stored.SessionId);
            return null;
        }

        var next = await AddTokenAsync(
            stored.UserId, stored.SessionId, stored.SessionStartedAtUtc, cancellationToken);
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

    private Task LockUserAsync(string userId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM AspNetUsers WITH (UPDLOCK) WHERE Id = {userId}", cancellationToken);

    private Task<int> RevokeAsync(IQueryable<RefreshToken> tokens, CancellationToken cancellationToken)
    {
        var now = Now;
        return tokens.Where(t => t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAtUtc, now), cancellationToken);
    }

    private async Task<string> AddTokenAsync(
        string userId, Guid sessionId, DateTime sessionStartedAtUtc, CancellationToken cancellationToken)
    {
        var raw = Convert.ToHexString(RandomNumberGenerator.GetBytes(TokenBytes));
        var now = Now;
        var tokenEnd = now.AddDays(_options.RefreshTokenDays);
        var sessionEnd = sessionStartedAtUtc.AddDays(_options.MaxSessionDays);

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            SessionId = sessionId,
            SessionStartedAtUtc = sessionStartedAtUtc,
            TokenHash = Hash(raw),
            CreatedAtUtc = now,
            ExpiresAtUtc = tokenEnd < sessionEnd ? tokenEnd : sessionEnd,
        });
        await db.SaveChangesAsync(cancellationToken);
        return raw;
    }
}
