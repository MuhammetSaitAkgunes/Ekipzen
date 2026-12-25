using MediatR;

namespace Ekipzen.Application.Features.Expiry;

/// <summary>Süresi yaklaşan ve geçen belgeleri, henüz haber verilmemiş kişilere bildirir. Yinelenebilir.</summary>
public sealed record SendExpiryRemindersCommand : IRequest<SendExpiryRemindersResult>;

/// <param name="Completed">
/// Okunamayan firma ve gönderilemeyen ileti yok. <c>false</c> ise istek yinelenir; yalnız eksik kalanlar gider.
/// </param>
/// <param name="EmailsSent">Bu istekte gönderilen ileti; kişi başına en çok birdir.</param>
public sealed record SendExpiryRemindersResult(
    bool Completed, int EmailsSent, int EmailsFailed, IReadOnlyList<ReminderCompanyDto> Companies);

/// <param name="Reason">Firma okunmadıysa nedeni. Yalnız operatör görür; firmanın verisinden bir şey taşımaz.</param>
public sealed record ReminderCompanyDto(int Id, string Name, ReminderOutcome Outcome, string? Reason);

public enum ReminderOutcome
{
    Checked,

    /// <summary>Firma açık değil: kurulumu yarım ya da bakımda. Açılınca sıradaki istekte bakılır.</summary>
    Skipped,

    Failed,
}

public interface IExpiryReminderSender
{
    Task<SendExpiryRemindersResult> SendAsync(CancellationToken cancellationToken);
}

public sealed class SendExpiryRemindersCommandHandler(IExpiryReminderSender sender)
    : IRequestHandler<SendExpiryRemindersCommand, SendExpiryRemindersResult>
{
    public Task<SendExpiryRemindersResult> Handle(
        SendExpiryRemindersCommand request, CancellationToken cancellationToken) => sender.SendAsync(cancellationToken);
}
