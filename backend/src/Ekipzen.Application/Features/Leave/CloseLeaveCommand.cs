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
    public string? Reason { get; init => field = InputText.Clean(value); }

    /// <summary>Gerekçe sağlık bilgisi taşıyabilir.</summary>
    public override string ToString() => nameof(CloseLeaveCommand);
}

public sealed class CloseLeaveCommandValidator : AbstractValidator<CloseLeaveCommand>
{
    public CloseLeaveCommandValidator()
    {
        RuleFor(x => x.Version).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500).MustBeReadable().WithName("Gerekçe");
    }
}

public sealed class CloseLeaveCommandHandler(ILeaveStore leaves) : IRequestHandler<CloseLeaveCommand, LeaveRequestDto>
{
    public Task<LeaveRequestDto> Handle(CloseLeaveCommand request, CancellationToken cancellationToken) =>
        request.Closing == LeaveClosing.Reject
            ? leaves.RejectAsync(request.EmployeeId, request.Id, request.Version, request.Reason, cancellationToken)
            : leaves.CancelAsync(request.EmployeeId, request.Id, request.Version, request.Reason, cancellationToken);
}
