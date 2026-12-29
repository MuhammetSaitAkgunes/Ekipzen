using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Platform;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.PayrollFiles;

/// <summary>Dosyaları kimin ne zaman indirdiği, en yenisi önce.</summary>
public sealed record ListPayrollFileDownloadsQuery : IRequest<PagedResult<PayrollFileDownloadDto>>
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

public sealed class ListPayrollFileDownloadsQueryValidator : AbstractValidator<ListPayrollFileDownloadsQuery>
{
    public ListPayrollFileDownloadsQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class ListPayrollFileDownloadsQueryHandler(IPayrollFileLog log, ICurrentAccess access)
    : IRequestHandler<ListPayrollFileDownloadsQuery, PagedResult<PayrollFileDownloadDto>>
{
    /// <remarks>Kaydın konusu müşavirin kendisi de olduğu için ona kapalıdır; belge erişim kaydıyla aynı kural.</remarks>
    public Task<PagedResult<PayrollFileDownloadDto>> Handle(
        ListPayrollFileDownloadsQuery request, CancellationToken cancellationToken) =>
        access.Role == AccessRole.CompanyAdmin
            ? log.ListAsync(request.Page, request.PageSize, cancellationToken)
            : throw new ForbiddenException("İndirme kaydını yalnız firmanın yetkilisi görür.", ErrorCodes.CompanyAdminRequired);
}
