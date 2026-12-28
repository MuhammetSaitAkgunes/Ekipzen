using Ekipzen.Application.Common;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Leave;

public enum LeaveClosing
{
    /// <summary>Bekleyen talep reddedilir.</summary>
    Reject,

    /// <summary>Bekleyen talepten vazgeçilir ya da onaylı izin iptal edilir.</summary>
    Cancel,
}

/// <summary>İzni gerekçesiyle reddeder ya da iptal eder.</summary>
public sealed record CloseLeaveCommand(int EmployeeId, int Id, byte[] Version, LeaveClosing Closing) : IRequest<LeaveRequestDto>
{
    /// <summary>Firmanın kendi notu; çalışana gösterilmez.</summary>
    public string? Reason { get; init => field = InputText.Clean(value); }

    /// <summary>Çalışanın kendi girişinde okuyacağı açıklama.</summary>
    public string? MessageToEmployee { get; init => field = InputText.Clean(value); }

    /// <summary>Gerekçe sağlık bilgisi taşıyabilir.</summary>
    public override string ToString() => nameof(CloseLeaveCommand);
}

public sealed class CloseLeaveCommandValidator : AbstractValidator<CloseLeaveCommand>
{
    public CloseLeaveCommandValidator()
    {
        RuleFor(x => x.Version).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500).MustBeReadable().WithName("Gerekçe");
        RuleFor(x => x.MessageToEmployee).MaximumLength(500).MustBeReadable().WithName("Çalışana açıklama");
    }
}

public sealed class CloseLeaveCommandHandler(ILeaveStore leaves) : IRequestHandler<CloseLeaveCommand, LeaveRequestDto>
{
    public Task<LeaveRequestDto> Handle(CloseLeaveCommand request, CancellationToken cancellationToken)
    {
        var notes = new LeaveClosingNotes(request.Reason, request.MessageToEmployee);
        return request.Closing == LeaveClosing.Reject
            ? leaves.RejectAsync(request.EmployeeId, request.Id, request.Version, notes, cancellationToken)
            : leaves.CancelAsync(request.EmployeeId, request.Id, request.Version, notes, cancellationToken);
    }
}

/// <param name="Reason">Firmanın kendi notu.</param>
/// <param name="MessageToEmployee">Çalışanın okuyacağı açıklama.</param>
public sealed record LeaveClosingNotes(string? Reason, string? MessageToEmployee)
{
    public override string ToString() => nameof(LeaveClosingNotes);
}
