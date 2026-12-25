using System.Globalization;
using Ekipzen.Application.Common;
using Ekipzen.Domain.Documents;
using MediatR;

namespace Ekipzen.Application.Features.Expiry;

/// <summary>Kişinin girebildiği bütün firmalarda süresi yaklaşan ve geçen belgeler; en eski son tarih önce.</summary>
public sealed record ListExpiringDocumentsQuery : IRequest<ExpiringDocumentsDto>;

/// <param name="WarningDays">Belge son tarihine kaç gün kala listeye girer.</param>
/// <param name="Companies">Bakılan firmalar; <c>available: false</c> olanın belgeleri okunamadı.</param>
/// <param name="Documents">Bütün firmaların belgeleri tek listede.</param>
public sealed record ExpiringDocumentsDto(
    int WarningDays, IReadOnlyList<ExpiryCompanyDto> Companies, IReadOnlyList<ExpiringDocumentDto> Documents);

public sealed record ExpiryCompanyDto(int Id, string Name, bool Available);

/// <param name="DaysLeft">Son tarihe kalan gün; eksiyse süresi geçmiştir.</param>
public sealed record ExpiringDocumentDto(
    int CompanyId,
    string CompanyName,
    int DocumentId,
    int EmployeeId,
    string EmployeeName,
    string TypeName,
    DateOnly ExpiresOn,
    int DaysLeft)
{
    public override string ToString() => $"{nameof(ExpiringDocumentDto)} {CompanyId}/{DocumentId}";
}

public sealed class ListExpiringDocumentsQueryHandler(IAccessibleCompanies companies, TimeProvider clock)
    : IRequestHandler<ListExpiringDocumentsQuery, ExpiringDocumentsDto>
{
    private static readonly StringComparer TurkishOrder =
        StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: true);

    public async Task<ExpiringDocumentsDto> Handle(
        ListExpiringDocumentsQuery request, CancellationToken cancellationToken)
    {
        var today = clock.TodayInTurkey();
        var readings = await companies.ReadAsync<IExpiringDocuments, IReadOnlyList<ExpiringDocument>>(
            (documents, token) => documents.ListAsync(today.AddDays(ExpirySchedule.WarningDays), token),
            cancellationToken);

        return new ExpiringDocumentsDto(
            ExpirySchedule.WarningDays,
            [.. readings.Select(r => new ExpiryCompanyDto(r.Company.Id, r.Company.Name, r.Available))],
            [.. readings
                .SelectMany(r => (r.Result ?? []).Select(d => ToDto(r.Company, d, today)))
                .OrderBy(d => d.ExpiresOn)
                .ThenBy(d => d.EmployeeName, TurkishOrder)
                .ThenBy(d => d.CompanyId)
                .ThenBy(d => d.DocumentId)]);
    }

    private static ExpiringDocumentDto ToDto(AccessibleCompany company, ExpiringDocument document, DateOnly today) => new(
        company.Id,
        company.Name,
        document.DocumentId,
        document.EmployeeId,
        document.EmployeeName,
        DocumentCatalog.Find(document.TypeCode)?.Name ?? document.TypeCode,
        document.ExpiresOn,
        document.ExpiresOn.DayNumber - today.DayNumber);
}
