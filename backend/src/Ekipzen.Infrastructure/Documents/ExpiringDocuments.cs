using Ekipzen.Application.Features.Expiry;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Documents;

public sealed class ExpiringDocuments(TenantDbContext db) : IExpiringDocuments
{
    private static readonly string[] MixedTypes =
        [.. DocumentCatalog.Categories.SelectMany(c => c.Types).Where(t => t.IsMixed).Select(t => t.Code)];

    /// <summary>Personelin elde tutulan belgeleri.</summary>
    private IQueryable<EmployeeDocument> Active =>
        db.Set<EmployeeDocument>().AsNoTracking().Where(d => d.WithdrawnAtUtc == null);

    private IQueryable<Employee> Working => db.Set<Employee>().Where(e => e.TerminationDate == null);

    public async Task<IReadOnlyList<ExpiringDocument>> ListAsync(DateOnly until, CancellationToken cancellationToken) =>
        await Expiring(until)
            .Join(Working, d => d.EmployeeId, e => e.Id, (d, e) => new ExpiringDocument(
                d.Id, e.Id, e.FirstName + " " + e.LastName, d.TypeCode, d.ExpiresOn!.Value))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ExpiryDate>> ListDatesAsync(DateOnly until, CancellationToken cancellationToken) =>
        await Expiring(until)
            .Join(Working, d => d.EmployeeId, e => e.Id, (d, _) => new ExpiryDate(d.Id, d.ExpiresOn!.Value))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// Yenilenen belge eskisinin yerine yazılmaz, yanına eklenir: aynı personelde aynı türün daha ileri tarihlisi
    /// varsa eskisi için uyarılmaz.
    /// </summary>
    private IQueryable<EmployeeDocument> Expiring(DateOnly until) => Active
        .Where(d => d.ExpiresOn <= until)
        .Where(d => MixedTypes.Contains(d.TypeCode) || !Active.Any(newer =>
            newer.EmployeeId == d.EmployeeId && newer.TypeCode == d.TypeCode && newer.ExpiresOn > d.ExpiresOn));
}
