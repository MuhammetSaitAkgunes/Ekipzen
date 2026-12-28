using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Timesheets;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Closing;

public sealed record ListMonthStatesQuery(int Year) : IRequest<IReadOnlyList<MonthStateDto>>;

public sealed record GetMonthClosingQuery(DateOnly Month) : IRequest<MonthClosingDto>;

public sealed record ListLeftOutMonthsQuery(int EmployeeId) : IRequest<IReadOnlyList<DateOnly>>;

/// <summary>Firma yetkilisi ayı onaylar ve kapatır.</summary>
public sealed record CloseMonthCommand(DateOnly Month, Guid RequestId, string Fingerprint) : IRequest
{
    /// <summary>Özet ücretlerden de hesaplanır, günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(CloseMonthCommand);
}

/// <summary>Kapanan ayı geri açar; firmanın onayı düşer.</summary>
public sealed record ReopenMonthCommand(DateOnly Month, int ClosingId, string? Reason) : IRequest
{
    public string? Reason { get; } = InputText.Clean(Reason);

    /// <summary>Gerekçede kişi adı ya da sağlık bilgisi geçebilir, günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(ReopenMonthCommand);
}

public sealed class ListMonthStatesQueryValidator : AbstractValidator<ListMonthStatesQuery>
{
    public ListMonthStatesQueryValidator() =>
        RuleFor(x => x.Year).Must(year => year is > 0 and < 9999 && TimesheetPeriod.Covers(new DateOnly(year, 1, 1)))
            .WithMessage(TimesheetPeriod.OutOfRange);
}

public sealed class GetMonthClosingQueryValidator : AbstractValidator<GetMonthClosingQuery>
{
    public GetMonthClosingQueryValidator() => RuleFor(x => x.Month).MustBeTimesheetMonth();
}

public sealed class CloseMonthCommandValidator : AbstractValidator<CloseMonthCommand>
{
    public CloseMonthCommandValidator()
    {
        RuleFor(x => x.Month).MustBeTimesheetMonth();
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Fingerprint).NotEmpty().MaximumLength(64);
    }
}

public sealed class ReopenMonthCommandValidator : AbstractValidator<ReopenMonthCommand>
{
    public ReopenMonthCommandValidator()
    {
        RuleFor(x => x.Month).MustBeTimesheetMonth();
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Ayın neden geri açıldığı yazılmalı.")
            .MaximumLength(500).MustBeReadable().WithName("Gerekçe");
    }
}

internal static class ClosingMonth
{
    public static void MustBeTimesheetMonth<T>(this IRuleBuilder<T, DateOnly> rule) => rule
        .Must(month => month.Day == 1).WithMessage("Ay, ilk günüyle yazılır.")
        .Must(TimesheetPeriod.Covers).WithMessage(TimesheetPeriod.OutOfRange);
}

/// <remarks>
/// Müşavir listeyi ve durumu görür, gerekçeyle ayı geri açabilir; ama kapatamaz: kapanış firmanın kendi sayılarını
/// onaylamasıdır, onu firma adına başkası veremez.
/// </remarks>
public sealed class ClosingHandler(IMonthClosingReader closings, IMonthClosingStore store, ICurrentAccess access) :
    IRequestHandler<ListMonthStatesQuery, IReadOnlyList<MonthStateDto>>,
    IRequestHandler<GetMonthClosingQuery, MonthClosingDto>,
    IRequestHandler<ListLeftOutMonthsQuery, IReadOnlyList<DateOnly>>,
    IRequestHandler<CloseMonthCommand>,
    IRequestHandler<ReopenMonthCommand>
{
    public Task<IReadOnlyList<MonthStateDto>> Handle(ListMonthStatesQuery request, CancellationToken cancellationToken) =>
        closings.OfYearAsync(request.Year, cancellationToken);

    public Task<MonthClosingDto> Handle(GetMonthClosingQuery request, CancellationToken cancellationToken) =>
        closings.OfMonthAsync(TimesheetMonth.Of(request.Month), cancellationToken);

    public Task<IReadOnlyList<DateOnly>> Handle(ListLeftOutMonthsQuery request, CancellationToken cancellationToken) =>
        closings.LeftOutOfAsync(request.EmployeeId, cancellationToken);

    public Task Handle(CloseMonthCommand request, CancellationToken cancellationToken) =>
        access.Role == AccessRole.CompanyAdmin
            ? store.CloseAsync(TimesheetMonth.Of(request.Month), request.RequestId, request.Fingerprint, cancellationToken)
            : throw new ForbiddenException(
                "Ayı yalnız firmanın yetkilisi onaylayıp kapatabilir.", ErrorCodes.CompanyAdminRequired);

    public Task Handle(ReopenMonthCommand request, CancellationToken cancellationToken) =>
        store.ReopenAsync(TimesheetMonth.Of(request.Month), request.ClosingId, request.Reason!, cancellationToken);
}
