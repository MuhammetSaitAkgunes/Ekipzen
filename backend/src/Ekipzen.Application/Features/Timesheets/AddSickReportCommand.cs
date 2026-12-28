using Ekipzen.Application.Features.Leave;
using Ekipzen.Domain.Leave;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Timesheets;

/// <summary>
/// İstirahat raporunu onaylı izin olarak yazar. Raporun ayrı bir puantaj kaydı yoktur: aynı gün iki yerde durup
/// birbirini tutmaz hale gelirdi.
/// </summary>
/// <param name="EmployeeId">Raporlu kişi.</param>
/// <param name="RequestId">Form açılırken üretilir, yeniden göndermede değişmez.</param>
/// <param name="StartDate">Raporun ilk günü.</param>
/// <param name="EndDate">Raporun son günü.</param>
public sealed record AddSickReportCommand(int EmployeeId, Guid RequestId, DateOnly? StartDate, DateOnly? EndDate)
    : IRequest<LeaveRequestDto>
{
    private const string SickLeave = "sick";

    /// <summary>Hataların alan adları, izin formundakilerle aynı olsun diye izin olarak doğrulanır.</summary>
    public LeaveDetails Leave => new() { Type = SickLeave, StartDate = StartDate, EndDate = EndDate };

    public override string ToString() => nameof(AddSickReportCommand);
}

public sealed class AddSickReportCommandValidator : AbstractValidator<AddSickReportCommand>
{
    public AddSickReportCommandValidator(IValidator<LeaveDetails> leave)
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Leave).SetValidator(leave);
    }
}

public sealed class AddSickReportCommandHandler(ILeaveStore leaves) : IRequestHandler<AddSickReportCommand, LeaveRequestDto>
{
    /// <summary>İki adım da yinelenebilir: arada kesilen istek yeniden gelince yarım kalan onayı tamamlar.</summary>
    public async Task<LeaveRequestDto> Handle(AddSickReportCommand request, CancellationToken cancellationToken)
    {
        var report = await leaves.CreateAsync(request.EmployeeId, request.RequestId, request.Leave, byEmployee: false, cancellationToken);
        return report.Status == LeaveRequestStatus.Pending
            ? await leaves.ApproveAsync(request.EmployeeId, report.Id, report.Version, allowOverdraft: false, cancellationToken)
            : report;
    }
}
