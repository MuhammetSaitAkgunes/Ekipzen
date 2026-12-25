using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Documents;

/// <remarks>Personel sayısından bağımsız iki sorgu; eksikler bellekte bulunur.</remarks>
public sealed class DocumentGapReader(TenantDbContext db, TimeProvider clock) : IDocumentGapReader
{
    private static readonly string[] RequiredCodes = [.. RequiredDocuments.Types.Select(t => t.Code)];

    public async Task<IReadOnlyList<EmployeeGapsDto>> ReadAsync(CancellationToken cancellationToken)
    {
        var employees = await db.Set<Employee>().AsNoTracking()
            .OrderBy(e => e.TerminationDate != null)
            .ThenBy(e => e.FirstName)
            .ThenBy(e => e.LastName)
            .ThenBy(e => e.Id)
            .Select(e => new { e.Id, e.FirstName, e.LastName, e.TerminationDate })
            .ToListAsync(cancellationToken);

        var documents = (await db.Set<EmployeeDocument>().AsNoTracking()
            .Where(d => d.WithdrawnAtUtc == null && RequiredCodes.Contains(d.TypeCode))
            .Select(d => new { d.EmployeeId, OnFile = new DocumentOnFile(d.Id, d.TypeCode, d.ExpiresOn) })
            .ToListAsync(cancellationToken))
            .ToLookup(d => d.EmployeeId, d => d.OnFile);

        var today = clock.TodayInTurkey();
        return
        [
            .. from employee in employees
               let gaps = RequiredDocuments.Check(employee.TerminationDate is not null, documents[employee.Id], today)
               where gaps.Any
               select new EmployeeGapsDto(
                   employee.Id, employee.FirstName, employee.LastName, employee.TerminationDate, gaps.Missing, gaps.Expired),
        ];
    }
}
