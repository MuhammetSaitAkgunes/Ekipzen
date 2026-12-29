using System.Diagnostics;
using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Reminders;
using Ekipzen.Infrastructure.Email;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Reminders;

public sealed class CompanyReminders(
    TenantDbContext db, ReminderDrafts drafts, IEmailSender email, ICurrentTenant tenant, ICurrentUser user, TimeProvider clock,
    ILogger<CompanyReminders> logger) : ICompanyReminders
{
    /// <summary>Bütün alıcılar için. Kişi ekranda bekliyor ve WhatsApp ancak bundan sonra açılıyor.</summary>
    private static readonly TimeSpan EmailLimit = TimeSpan.FromSeconds(20);

    public async Task<ReminderPreviewDto> PreviewAsync(CancellationToken cancellationToken)
    {
        var draft = await drafts.ReadAsync(cancellationToken);
        return new ReminderPreviewDto(
            draft.Text.Full, draft.OmittedFromWhatsApp, [.. draft.Recipients.Select(r => new ReminderRecipientDto(r.Name, r.Email.ToLowerInvariant()))],
            draft.HasInvitedAdmin, draft.Contact?.WhatsAppNumber, draft.Contact?.Version, draft.CanBeSent ? draft.Fingerprint() : null,
            draft.Last?.ToDto());
    }

    public async Task<ReminderResultDto> SendAsync(Guid requestId, string fingerprint, CancellationToken cancellationToken)
    {
        if (await FindAsync(requestId, cancellationToken) is { } earlier)
        {
            return await RepeatAsync(earlier, fingerprint, cancellationToken);
        }

        var draft = await drafts.ReadAsync(cancellationToken);
        if (!draft.CanBeSent || draft.Fingerprint() != fingerprint)
        {
            throw Changed();
        }

        var reminder = new CompanyReminder
        {
            Number = draft.LastNumber + 1,
            CreationRequestId = requestId,
            RemindedAtUtc = clock.GetUtcNow().UtcDateTime,
            RemindedByUserId = user.RequiredUserId,
            RemindedByName = draft.SenderName,
            Recipients = draft.Recipients.Count,
            HasWhatsApp = draft.WhatsAppLink is not null,
        };
        db.Add(reminder);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsDuplicateKey(ex))
        {
            db.ChangeTracker.Clear();
            return await FindAsync(requestId, cancellationToken) is { } same
                ? await RepeatAsync(same, fingerprint, cancellationToken)
                : throw Changed();
        }

        // Buradan sonra istek bırakılsa da sürer: giden ileti kayda geçmezse ekran onu gitmemiş gösterirdi.
        var (sent, failed) = await SendEmailsAsync(draft);
        reminder.RecordEmails(sent, failed);
        await db.SaveChangesAsync(CancellationToken.None);
        logger.LogInformation(
            "Firmaya hatırlatma yapıldı. Firma={TenantId} Yapan={UserId} Gönderilen={Sent} Gönderilemeyen={Failed} WhatsApp={HasWhatsApp}",
            tenant.Id, reminder.RemindedByUserId, sent, failed, reminder.HasWhatsApp);
        return new ReminderResultDto(reminder.ToDto(), draft.WhatsAppLink);
    }

    public async Task SaveWhatsAppNumberAsync(string? number, byte[]? version, CancellationToken cancellationToken)
    {
        var stored = await db.Set<CompanyContact>().SingleOrDefaultAsync(cancellationToken);
        if (stored?.WhatsAppNumber == number)
        {
            return;
        }

        if (stored is null ? version is not null : version is null || !stored.Version.AsSpan().SequenceEqual(version))
        {
            throw NumberChanged();
        }

        Write(stored, number);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlErrors.IsDuplicateKey(ex))
        {
            throw NumberChanged();
        }
    }

    private void Write(CompanyContact? stored, string? number)
    {
        var (now, userId) = (clock.GetUtcNow().UtcDateTime, user.RequiredUserId);
        if (number is null)
        {
            db.Remove(stored!);
        }
        else if (stored is null)
        {
            db.Add(new CompanyContact { WhatsAppNumber = number, UpdatedAtUtc = now, UpdatedByUserId = userId });
        }
        else
        {
            (stored.WhatsAppNumber, stored.UpdatedAtUtc, stored.UpdatedByUserId) = (number, now, userId);
        }
    }

    private Task<CompanyReminder?> FindAsync(Guid requestId, CancellationToken cancellationToken) =>
        db.Set<CompanyReminder>().AsNoTracking().FirstOrDefaultAsync(r => r.CreationRequestId == requestId, cancellationToken);

    /// <summary>
    /// Yanıtı ulaşmayan isteğin yinelenmesi: e-posta yeniden gitmez. WhatsApp metni saklanmadığı için o anki haliyle kurulur;
    /// bağlantı ancak kişinin gönderirken gördüğüyle aynıysa ve hatırlatma hâlâ firmanın sonuncusuysa döner.
    /// </summary>
    private async Task<ReminderResultDto> RepeatAsync(CompanyReminder reminder, string fingerprint, CancellationToken cancellationToken)
    {
        var draft = await drafts.ReadAsync(cancellationToken);
        var isUnchanged = draft.CanBeSent && draft.Last?.Id == reminder.Id && draft.Fingerprint(reminder.Number - 1) == fingerprint;
        return new ReminderResultDto(reminder.ToDto(), isUnchanged ? draft.WhatsAppLink : null);
    }

    /// <returns>Gönderilen ve gönderilemeyen. Yolda kesilen ileti ikisine de girmez, gidip gitmediği bilinmez.</returns>
    private async Task<(int Sent, int Failed)> SendEmailsAsync(ReminderDraft draft)
    {
        using var limit = new CancellationTokenSource(EmailLimit);
        var (sent, failed) = (0, 0);
        foreach (var recipient in draft.Recipients)
        {
            switch (await TrySendAsync(recipient, draft, limit.Token))
            {
                case Outcome.Sent: sent++; break;
                case Outcome.Failed: failed++; break;
                case Outcome.Unknown: break;
                default: throw new UnreachableException();
            }
        }

        return (sent, failed);
    }

    private async Task<Outcome> TrySendAsync(ReminderRecipient recipient, ReminderDraft draft, CancellationToken limit)
    {
        if (limit.IsCancellationRequested)
        {
            return Outcome.Failed;
        }

        try
        {
            await email.SendAsync(
                new EmailMessage(recipient.Email, $"{InputText.Clean(draft.CompanyName)}: Ekipzen'de bekleyen işler", draft.Text.Full), limit);
            return Outcome.Sent;
        }
        catch (Exception ex)
        {
            // Hatanın yalnız türü yazılır: e-posta sunucusunun mesajı alıcının adresini taşıyabilir.
            logger.LogError(
                "Firma hatırlatması gönderilemedi. Firma={TenantId} Kişi={UserId} Hata={ErrorType}",
                tenant.Id, recipient.UserId, ex.GetType().Name);
            return SmtpFailures.IsRefusal(ex) ? Outcome.Failed : Outcome.Unknown;
        }
    }

    private static ConflictException Changed() => new(
        "Siz bakarken bu firmadan beklenenler değişti ya da başkası hatırlatma yaptı. Hiçbir şey gönderilmedi; güncel hatırlatmaya bakıp yeniden deneyin.",
        ErrorCodes.RecordChanged);

    private static ConflictException NumberChanged() => new(
        "Firmanın numarası siz bakarken değişti. Güncel numaraya bakıp yeniden deneyin.", ErrorCodes.RecordChanged);

    private enum Outcome
    {
        Sent,
        Failed,
        Unknown,
    }
}
