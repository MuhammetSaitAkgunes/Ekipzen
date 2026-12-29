using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Reminders;
using Ekipzen.Infrastructure.Email;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Reminders;

public sealed class CompanyReminders(
    TenantDbContext db, ReminderDrafts drafts, ReminderMailer mailer, ICurrentTenant tenant, ICurrentUser user, TimeProvider clock,
    ILogger<CompanyReminders> logger) : ICompanyReminders
{
    /// <summary>Bütün alıcılar için. Kişi ekranda bekliyor.</summary>
    private static readonly TimeSpan EmailLimit = TimeSpan.FromSeconds(20);

    public async Task<ReminderPreviewDto> PreviewAsync(CancellationToken cancellationToken)
    {
        var draft = await drafts.ReadAsync(cancellationToken);
        return new ReminderPreviewDto(
            draft.HasWork,
            new ReminderEmailDto(
                draft.Text, [.. draft.Recipients.Select(r => new ReminderRecipientDto(r.Name, r.Email.ToLowerInvariant()))],
                draft.HasInvitedAdmin, draft.Fingerprint(ReminderChannel.Email)),
            new ReminderWhatsAppDto(
                draft.WhatsApp?.Text, draft.WhatsApp?.Omitted ?? 0, draft.Contact?.WhatsAppNumber, draft.Contact?.Version,
                draft.Fingerprint(ReminderChannel.WhatsApp)),
            draft.Last.Latest);
    }

    public async Task<ReminderResultDto> SendAsync(
        Guid requestId, ReminderChannel channel, string fingerprint, CancellationToken cancellationToken)
    {
        if (await FindAsync(requestId, cancellationToken) is { } earlier)
        {
            return await RepeatAsync(earlier, fingerprint, cancellationToken);
        }

        var draft = await drafts.ReadAsync(cancellationToken);
        if (draft.Fingerprint(channel) != fingerprint)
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
            Recipients = channel == ReminderChannel.Email ? draft.Recipients.Count : 0,
            HasWhatsApp = channel == ReminderChannel.WhatsApp,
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

        if (channel == ReminderChannel.Email)
        {
            // Buradan sonra istek bırakılsa da sürer: giden ileti kayda geçmezse ekran onu gitmemiş gösterirdi.
            var outcomes = await SendEmailsAsync(draft);
            reminder.RecordEmails(outcomes.Count(o => o == EmailOutcome.Sent), outcomes.Count(o => o == EmailOutcome.Failed));
            await db.SaveChangesAsync(CancellationToken.None);
        }

        logger.LogInformation(
            "Firmaya hatırlatma yapıldı. Firma={TenantId} Yapan={UserId} Yol={Channel} Gönderilen={Sent} Gönderilemeyen={Failed}",
            tenant.Id, reminder.RemindedByUserId, channel, reminder.EmailsSent, reminder.EmailsFailed);
        return new ReminderResultDto(reminder.ToDto(), reminder.HasWhatsApp ? draft.WhatsApp!.Link : null);
    }

    public async Task<IReadOnlyList<ReminderDto>> ListAsync(DateTime sinceUtc, CancellationToken cancellationToken) =>
        (await db.Set<CompanyReminder>().AsNoTracking().Where(r => r.RemindedAtUtc >= sinceUtc)
            .OrderByDescending(r => r.Number).ToListAsync(cancellationToken)).ConvertAll(r => r.ToDto());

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
        var isUnchanged = reminder.HasWhatsApp && draft.Last.Manual?.Id == reminder.Id
            && draft.Fingerprint(ReminderChannel.WhatsApp, reminder.Number - 1) == fingerprint;
        return new ReminderResultDto(reminder.ToDto(), isUnchanged ? draft.WhatsApp!.Link : null);
    }

    private async Task<IReadOnlyList<EmailOutcome>> SendEmailsAsync(ReminderDraft draft)
    {
        using var limit = new CancellationTokenSource(EmailLimit);
        var outcomes = new List<EmailOutcome>(draft.Recipients.Count);
        foreach (var recipient in draft.Recipients)
        {
            var message = new EmailMessage(recipient.Email, ReminderText.SubjectOf(draft.CompanyName), draft.Text);
            outcomes.Add(await mailer.SendAsync(recipient.UserId, message, limit.Token));
        }

        return outcomes;
    }

    private static ConflictException Changed() => new(
        "Siz bakarken bu firmadan beklenenler değişti ya da firmaya başka bir hatırlatma yapıldı. Hiçbir şey gönderilmedi; güncel hatırlatmaya bakıp yeniden deneyin.",
        ErrorCodes.RecordChanged);

    private static ConflictException NumberChanged() => new(
        "Firmanın numarası siz bakarken değişti. Güncel numaraya bakıp yeniden deneyin.", ErrorCodes.RecordChanged);
}
