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
    TenantDbContext db, PlatformDbContext platform, ICompanyStatusReader status, ICurrentTenant tenant, ICurrentAccess access,
    ICurrentUser user, IConfiguration configuration)
{
    public async Task<ReminderDraft> ReadAsync(CancellationToken cancellationToken)
    {
        var userId = user.RequiredUserId;
        var sender = await platform.Users.Where(u => u.Id == userId).Select(u => u.DisplayName).SingleAsync(cancellationToken);
        var work = (await status.ReadAsync(cancellationToken)).Work;
        var admins = await ReadAdminsAsync(cancellationToken);
        return new ReminderDraft
        {
            CompanyName = access.CompanyName,
            SenderName = sender,
            HasWork = work.ConcernsCompany,
            Text = new ReminderText(
                work, access.CompanyName, sender, $"{configuration["App:BaseUrl"]!.TrimEnd('/')}/app/f/{tenant.Id}"),
            Recipients = admins.FindAll(a => a.HasLoggedIn),
            HasInvitedAdmin = admins.Exists(a => !a.HasLoggedIn),
            Contact = await db.Set<CompanyContact>().AsNoTracking().SingleOrDefaultAsync(cancellationToken),
            Last = await db.FindLastReminderAsync(cancellationToken),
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

public sealed record ReminderRecipient(string UserId, string Name, string Email, bool HasLoggedIn)
{
    public override string ToString() => $"{nameof(ReminderRecipient)} {UserId}";
}

public sealed class ReminderDraft
{
    private (string Link, int Omitted)? _whatsApp;

    public required string CompanyName { get; init; }

    public required string SenderName { get; init; }

    /// <summary>Firmadan beklenen bir şey var mı?</summary>
    public required bool HasWork { get; init; }

    public required ReminderText Text { get; init; }

    public required IReadOnlyList<ReminderRecipient> Recipients { get; init; }

    public required bool HasInvitedAdmin { get; init; }

    public required CompanyContact? Contact { get; init; }

    public required CompanyReminder? Last { get; init; }

    /// <summary>Hiç hatırlatılmadıysa sıfır.</summary>
    public int LastNumber => Last?.Number ?? 0;

    public bool CanBeSent => HasWork && (Recipients.Count > 0 || Contact is not null);

    public string? WhatsAppLink => Contact is null ? null : WhatsApp.Link;

    public int OmittedFromWhatsApp => Contact is null ? 0 : WhatsApp.Omitted;

    private (string Link, int Omitted) WhatsApp => _whatsApp ??= Text.ToWhatsApp(Contact!.WhatsAppNumber, Recipients.Count > 0);

    /// <summary>
    /// Kişinin gördüğü her şeyin özeti: metin, alıcılar, numara ve son hatırlatma. Sonuncusu, iki müşavirin ya da iki sekmenin
    /// aynı firmaya art arda hatırlatmasını durdurur.
    /// </summary>
    public string Fingerprint() => Fingerprint(LastNumber);

    /// <param name="lastNumber">Kişi bakarken firmanın son hatırlatmasının numarası.</param>
    public string Fingerprint(int lastNumber) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(
        '\n', [Text.Full, .. Recipients.Select(r => r.Email), Contact?.WhatsAppNumber, $"{lastNumber}"]))));
}
