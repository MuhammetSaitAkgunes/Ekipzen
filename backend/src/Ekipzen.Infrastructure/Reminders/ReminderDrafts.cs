using System.Security.Cryptography;
using System.Text;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Reminders;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Ekipzen.Infrastructure.Reminders;

/// <summary>Şimdi gönderilse gidecek hatırlatma. Ön izleme de gönderme de buradan okur; ikisi farklı metin kuramaz.</summary>
public sealed class ReminderDrafts(
    TenantDbContext db, PlatformDbContext platform, ICompanyStatusReader status, LastReminders reminders, ICurrentTenant tenant,
    ICurrentAccess access, ICurrentUser user, IConfiguration configuration, TimeProvider clock)
{
    public async Task<ReminderDraft> ReadAsync(CancellationToken cancellationToken)
    {
        var userId = user.RequiredUserId;
        var sender = await platform.Users.Where(u => u.Id == userId).Select(u => u.DisplayName).SingleAsync(cancellationToken);
        var work = await status.ReadPendingAsync(clock.TodayInTurkey(), cancellationToken);
        var admins = await ReadAdminsAsync(cancellationToken);
        var contact = await db.Set<CompanyContact>().AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        var text = new ReminderText(
            work, access.CompanyName, new ReminderSignature([sender], IsAutomatic: false), CompanyPage.AddressOf(configuration, tenant.Id));
        return new ReminderDraft
        {
            CompanyName = access.CompanyName,
            SenderName = sender,
            HasWork = work.ConcernsCompany,
            Text = text.Full,
            WhatsApp = contact is null ? null : text.ToWhatsApp(contact.WhatsAppNumber),
            Recipients = admins.FindAll(a => a.HasLoggedIn),
            HasInvitedAdmin = admins.Exists(a => !a.HasLoggedIn),
            Contact = contact,
            Last = await reminders.ReadAsync(cancellationToken),
        };
    }

    /// <remarks>
    /// Davetini kabul etmemiş yetkilinin adresi doğrulanmamıştır; çalışan adı taşıyan ileti yanlış yazılmış bir adrese gitmesin.
    /// </remarks>
    private Task<List<ReminderRecipient>> ReadAdminsAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenant.Id;
        return platform.TenantAccesses
            .Where(a => a.TenantId == tenantId && a.Role == AccessRole.CompanyAdmin && a.RevokedAtUtc == null)
            .Join(platform.Users, a => a.UserId, u => u.Id, (a, u) => u)
            .OrderBy(u => u.DisplayName).ThenBy(u => u.Id)
            .Select(u => new ReminderRecipient(u.Id, u.DisplayName, u.Email!, u.PasswordHash != null))
            .ToListAsync(cancellationToken);
    }
}

/// <summary>Hatırlatmadaki bağlantı: firmanın Ekipzen'deki sayfası.</summary>
internal static class CompanyPage
{
    public static string AddressOf(IConfiguration configuration, int tenantId) => $"{configuration["App:BaseUrl"]!.TrimEnd('/')}/app/f/{tenantId}";
}

public sealed record ReminderRecipient(string UserId, string Name, string Email, bool HasLoggedIn)
{
    public override string ToString() => $"{nameof(ReminderRecipient)} {UserId}";
}

public sealed class ReminderDraft
{
    public required string CompanyName { get; init; }

    public required string SenderName { get; init; }

    /// <summary>Firmadan beklenen bir şey var mı?</summary>
    public required bool HasWork { get; init; }

    /// <summary>E-postanın metni.</summary>
    public required string Text { get; init; }

    /// <summary>Numara yazılmamışsa boş.</summary>
    public required WhatsAppMessage? WhatsApp { get; init; }

    public required IReadOnlyList<ReminderRecipient> Recipients { get; init; }

    public required bool HasInvitedAdmin { get; init; }

    public required CompanyContact? Contact { get; init; }

    public required LastReminderPair Last { get; init; }

    /// <summary>Elle hiç hatırlatılmadıysa sıfır.</summary>
    public int LastNumber => Last.Manual?.Number ?? 0;

    /// <summary>
    /// Kişinin o yolda gördüğü her şeyin özeti: metin, kime gideceği ve son hatırlatmalar. Sonuncusu, iki müşavirin, iki sekmenin
    /// ya da kendiliğinden gidenle elle yapılanın art arda aynı firmaya düşmesini durdurur.
    /// </summary>
    /// <param name="channel">Hatırlatmanın yolu.</param>
    /// <param name="lastNumber">Kişi bakarken firmanın elle yapılan son hatırlatmasının numarası; yazılmazsa şimdiki.</param>
    /// <returns>Hatırlatılacak bir şey yoksa ya da bu yoldan ulaşılamıyorsa boş.</returns>
    public string? Fingerprint(ReminderChannel channel, int? lastNumber = null)
    {
        IReadOnlyList<string> target = channel == ReminderChannel.Email
            ? [.. Recipients.Select(r => r.Email)]
            : WhatsApp is null ? [] : [WhatsApp.Number];
        if (!HasWork || target.Count == 0)
        {
            return null;
        }

        var shown = string.Join('\n', [
            $"{channel}", channel == ReminderChannel.Email ? Text : WhatsApp!.Text, .. target, $"{lastNumber ?? LastNumber}",
            $"{Last.Automatic?.RemindedAtUtc.Ticks}"]);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(shown)));
    }
}
