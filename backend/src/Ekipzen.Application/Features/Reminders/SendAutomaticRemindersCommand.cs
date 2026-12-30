using MediatR;

namespace Ekipzen.Application.Features.Reminders;

/// <summary>Günü gelen hatırlatmaları, henüz almamış kişilere yollar. Her gün gelir, yinelenebilir.</summary>
/// <param name="Today">Yalnız yerelde denemek için: istek o gün gelmiş sayılır. Boşsa bugün.</param>
public sealed record SendAutomaticRemindersCommand(DateOnly? Today = null) : IRequest<SendAutomaticRemindersResult>;

/// <param name="Completed">
/// Okunamayan firma ve gitmediği kesin olan ileti yok. <c>false</c> ise istek yinelenir; yalnız eksik kalanlar gider.
/// </param>
/// <param name="EmailsUnknown">Gidip gitmediği bilinmeyen ileti. Gitmiş olabileceği için yinelenmez.</param>
public sealed record SendAutomaticRemindersResult(
    bool Completed, int EmailsSent, int EmailsFailed, int EmailsUnknown, IReadOnlyList<ReminderCompanyDto> Companies);

/// <param name="Reason">Firma okunmadıysa nedeni. Yalnız operatör görür; firmanın verisinden bir şey taşımaz.</param>
public sealed record ReminderCompanyDto(int Id, string Name, ReminderOutcome Outcome, string? Reason);

public enum ReminderOutcome
{
    Checked,

    /// <summary>Firma açık değil: kurulumu yarım ya da bakımda. Açılınca sıradaki istekte bakılır.</summary>
    Skipped,

    Failed,
}

public interface IAutomaticReminderSender
{
    Task<SendAutomaticRemindersResult> SendAsync(DateOnly? today, CancellationToken cancellationToken);
}

public sealed class SendAutomaticRemindersCommandHandler(IAutomaticReminderSender sender)
    : IRequestHandler<SendAutomaticRemindersCommand, SendAutomaticRemindersResult>
{
    public Task<SendAutomaticRemindersResult> Handle(SendAutomaticRemindersCommand request, CancellationToken cancellationToken) =>
        sender.SendAsync(request.Today, cancellationToken);
}
