using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Reminders;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Reminders;

public sealed record GetReminderPreviewQuery : IRequest<ReminderPreviewDto>;

public sealed record SendReminderCommand(Guid RequestId, ReminderChannel Channel, string Fingerprint) : IRequest<ReminderResultDto>
{
    public override string ToString() => nameof(SendReminderCommand);
}

/// <param name="Number">Herhangi bir yazılışla; boşsa kayıtlı numara silinir.</param>
/// <param name="Version">Düzeltilen numaranın okunduğu andaki sürümü; ilk numarada boş.</param>
public sealed record SaveWhatsAppNumberCommand(string? Number, byte[]? Version) : IRequest
{
    public override string ToString() => nameof(SaveWhatsAppNumberCommand);
}

public sealed class SendReminderCommandValidator : AbstractValidator<SendReminderCommand>
{
    public SendReminderCommandValidator()
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.Fingerprint).NotEmpty().MaximumLength(64);
    }
}

public sealed class SaveWhatsAppNumberCommandValidator : AbstractValidator<SaveWhatsAppNumberCommand>
{
    public SaveWhatsAppNumberCommandValidator() => RuleFor(x => x.Number)
        .Must(number => string.IsNullOrWhiteSpace(number) || WhatsAppNumber.Normalize(number) is not null)
        .WithMessage("Numara okunamadı. Türkiye numarasını 0532 000 00 00 gibi, yabancı numarayı + ve ülke koduyla yazın.");
}

/// <remarks>Hatırlatan müşavirdir; firma yetkilisi kendine hatırlatma göndermez.</remarks>
public sealed class ReminderHandler(ICompanyReminders reminders, ICurrentAccess access) :
    IRequestHandler<GetReminderPreviewQuery, ReminderPreviewDto>,
    IRequestHandler<SendReminderCommand, ReminderResultDto>,
    IRequestHandler<SaveWhatsAppNumberCommand>
{
    public Task<ReminderPreviewDto> Handle(GetReminderPreviewQuery request, CancellationToken cancellationToken)
    {
        EnsureAdvisor();
        return reminders.PreviewAsync(cancellationToken);
    }

    public Task<ReminderResultDto> Handle(SendReminderCommand request, CancellationToken cancellationToken)
    {
        EnsureAdvisor();
        return reminders.SendAsync(request.RequestId, request.Channel, request.Fingerprint, cancellationToken);
    }

    public Task Handle(SaveWhatsAppNumberCommand request, CancellationToken cancellationToken)
    {
        EnsureAdvisor();
        return reminders.SaveWhatsAppNumberAsync(WhatsAppNumber.Normalize(request.Number), request.Version, cancellationToken);
    }

    private void EnsureAdvisor()
    {
        if (access.Role != AccessRole.Advisor)
        {
            throw new ForbiddenException("Firmaya hatırlatmayı yalnız mali müşaviri yapabilir.", ErrorCodes.AdvisorRequired);
        }
    }
}
