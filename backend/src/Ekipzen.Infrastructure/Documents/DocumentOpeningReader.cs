using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Domain.Documents;
using Ekipzen.Infrastructure.Retention;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Documents;

public sealed class DocumentOpeningReader(TenantDbContext db) : IDocumentOpeningReader
{
    public async Task<PagedResult<DocumentOpeningDto>> ListAsync(
        ListDocumentOpeningsQuery query, CancellationToken cancellationToken)
    {
        // Belge kalıcı olarak silinse de onu kimin açtığı kayıtta kalır.
        var openings = db.Set<DocumentOpening>().AsNoTracking().WithErased();
        if (query.EmployeeId is { } employeeId)
        {
            openings = openings.Where(o => o.EmployeeId == employeeId);
        }

        var total = await openings.CountAsync(cancellationToken);
        var page = await openings
            .OrderByDescending(o => o.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(o => new DocumentOpeningDto
            {
                Id = o.Id,
                OpenedAtUtc = DateTime.SpecifyKind(o.OpenedAtUtc, DateTimeKind.Utc),
                Role = o.OpenedByRole,
                Name = o.OpenedByName,
                Email = o.OpenedByEmail,
                EmployeeId = o.EmployeeId,
                FirstName = o.Employee!.FirstName,
                LastName = o.Employee.LastName,

                // Firma kabul ederken türü düzeltmiş olabilir; doğrusu arşivdekidir.
                Type = o.Document != null ? o.Document.TypeCode
                    : o.Submission!.Document != null ? o.Submission.Document.TypeCode
                    : o.Submission.TypeCode,
                AddedAtUtc = DateTime.SpecifyKind(
                    o.Document != null ? o.Document.CreatedAtUtc : o.Submission!.CreatedAtUtc, DateTimeKind.Utc),
                IsSubmission = o.SubmissionId != null,
            })
            .ToListAsync(cancellationToken);
        return new PagedResult<DocumentOpeningDto>(page, total, query.Page, query.PageSize);
    }
}
