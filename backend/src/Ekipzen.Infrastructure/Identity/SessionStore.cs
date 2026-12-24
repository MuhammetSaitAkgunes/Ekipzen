using System.Security.Cryptography;
using System.Text;
using Ekipzen.Application.Common;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ekipzen.Infrastructure.Identity;

/// <summary>
/// Oturum kayıtları. Oturum açan ya da yenileyen her işlem önce kişi satırını kilitler, sonra
/// oturum kayıtlarına dokunur (<see cref="PlatformDbContext.LockUserAsync"/>).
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

    /// <summary>Yeni oturum açar.</summary>
    /// <remarks>Kişi satırını kilitlemiş bir işlemin içinde çağrılır (<see cref="PasswordVerifier"/>).</remarks>
    public async Task<OpenedSession> StartAsync(string userId, CancellationToken cancellationToken)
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
    /// Erişim token'ı oturumu kapandıktan sonra da süresi dolana kadar geçerli görünür. Yeni oturum
    /// açan ya da firma verisine giden istek, oturumun kendisine bununla bakar.
    /// </summary>
    public Task<bool> IsOpenAsync(UserSession session, CancellationToken cancellationToken) =>
        db.RefreshTokens.AnyAsync(
            t => t.SessionId == session.SessionId && t.UserId == session.UserId && t.RevokedAtUtc == null,
            cancellationToken);

    /// <summary>
    /// Token'ı yenisiyle değiştirir. Süresi dolmuş ya da kullanılmış token oturumunu kapatır ve
    /// <c>null</c> döner.
    /// </summary>
    public async Task<OpenedSession?> RotateAsync(
        string refreshToken, CancellationToken cancellationToken)
    {
        var stored = await FindAsync(refreshToken, cancellationToken);
        if (stored is null)
        {
            return null;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockUserAsync(stored.UserId, cancellationToken);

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
        return next;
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

    private async Task<OpenedSession> AddTokenAsync(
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
        return new OpenedSession(new UserSession(userId, sessionId), raw);
    }
}

/// <param name="Session">Erişim token'ına yazılacak kişi ve oturum.</param>
/// <param name="RefreshToken">Ham yenileme token'ı. Başka hiçbir yerde kalmaz.</param>
public sealed record OpenedSession(UserSession Session, string RefreshToken);
