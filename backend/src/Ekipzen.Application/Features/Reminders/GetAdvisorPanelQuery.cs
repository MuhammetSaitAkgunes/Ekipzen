using Ekipzen.Application.Common;
using Ekipzen.Domain.Platform;
using MediatR;

namespace Ekipzen.Application.Features.Reminders;

/// <summary>Kişinin müşaviri olduğu bütün firmalar ve her birinin neyi beklediği; acil olan önce.</summary>
public sealed record GetAdvisorPanelQuery : IRequest<IReadOnlyList<PanelCompanyDto>>;

/// <param name="Status">Firma şu an okunamıyorsa boş.</param>
public sealed record PanelCompanyDto(int Id, string Name, PanelStatusDto? Status);

/// <param name="Months">Kapatılmayı bekleyen aylar, eskiden yeniye.</param>
/// <param name="Expired">Süresi dolmuş belge sayısı.</param>
/// <param name="Missing">Eksik zorunlu belge sayısı.</param>
/// <param name="Payrolls">Müşavirin onayını bekleyen aylar, eskiden yeniye.</param>
/// <param name="ConcernsCompany">Firmaya hatırlatılacak bir şey var.</param>
public sealed record PanelStatusDto(
    IReadOnlyList<AwaitedMonth> Months, int Expired, int Missing, IReadOnlyList<AwaitedPayroll> Payrolls, bool ConcernsCompany,
    ReminderDto? LastReminder);

public sealed class GetAdvisorPanelQueryHandler(IAccessibleCompanies companies)
    : IRequestHandler<GetAdvisorPanelQuery, IReadOnlyList<PanelCompanyDto>>
{
    public async Task<IReadOnlyList<PanelCompanyDto>> Handle(GetAdvisorPanelQuery request, CancellationToken cancellationToken)
    {
        var readings = await companies.ReadAsync<ICompanyStatusReader, CompanyStatus>(
            (status, limit) => status.ReadAsync(limit), cancellationToken);

        // Kişi kendi firmasının yetkilisi de olabilir; panel müşavirin işidir.
        return
        [
            .. readings.Where(r => r.Company.Role == AccessRole.Advisor)
                .Select(r => new PanelCompanyDto(r.Company.Id, r.Company.Name, r.Available ? ToDto(r.Result!) : null))
                .Order(Urgency),
        ];
    }

    /// <summary>
    /// Kapanmamış ayı en çok olan önce: kapanış gecikince bordro da gecikir. Sonra müşavirin kendi onayı, sonra belgeler.
    /// Okunamayan firmanın ne beklediği bilinmez, sıraya girmez, sonda durur. Eşitlerde ada göre gelen sıra korunur.
    /// </summary>
    private static readonly IComparer<PanelCompanyDto> Urgency = Comparer<PanelCompanyDto>.Create(
        (a, b) => UrgencyOf(b).CompareTo(UrgencyOf(a)));

    private static (int, int, int, int) UrgencyOf(PanelCompanyDto company) => company.Status is { } status
        ? (status.Months.Count, status.Payrolls.Count(p => p.CanBeCalculated), status.Expired, status.Missing)
        : (-1, 0, 0, 0);

    private static PanelStatusDto ToDto(CompanyStatus status) => new(
        status.Work.Months, status.Work.Expired.Count, status.Work.Missing.Count, status.Work.Payrolls, status.Work.ConcernsCompany,
        status.LastReminder);
}
