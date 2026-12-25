using Ekipzen.Application.Features.Expiry;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Documents;

/// <remarks>Tek sorgu; hangi belgenin ötekinin yenisi olduğuna bellekte <see cref="DocumentRenewal"/> karar verir.</remarks>
public sealed class ExpiringDocuments(TenantDbContext db) : IExpiringDocuments
{
    public async Task<IReadOnlyList<ExpiringDocument>> ListAsync(DateOnly until, CancellationToken cancellationToken)
    {
        var active = db.Set<EmployeeDocument>().AsNoTracking().Where(d => d.WithdrawnAtUtc == null);

        // Süresi yaklaşan belgenin aynı türdeki kardeşleri de gelir: yenisi onların arasında olabilir.
        var candidates = await active
            .Where(d => active.Any(due =>
                due.EmployeeId == d.EmployeeId && due.TypeCode == d.TypeCode && due.ExpiresOn <= until))
            .Join(db.Set<Employee>().Where(e => e.TerminationDate == null), d => d.EmployeeId, e => e.Id, (d, e) => new
            {
                EmployeeId = e.Id,
                EmployeeName = e.FirstName + " " + e.LastName,
                OnFile = new DocumentOnFile(d.Id, d.TypeCode, d.ExpiresOn),
            })
            .ToListAsync(cancellationToken);

        return
        [
            .. from candidate in candidates
               group candidate.OnFile by (candidate.EmployeeId, candidate.EmployeeName, candidate.OnFile.TypeCode) into sameType
               from document in DocumentRenewal.Watched(sameType.Key.TypeCode, sameType)
               let expiresOn = document.ExpiresOn!.Value
               where expiresOn <= until
               select new ExpiringDocument(
                   document.Id, sameType.Key.EmployeeId, sameType.Key.EmployeeName, document.TypeCode, expiresOn),
        ];
    }
}
