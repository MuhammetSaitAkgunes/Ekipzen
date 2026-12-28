using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Self;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Self;

/// <remarks>Kartın tamamı okunmaz: şifreli alanlar bu istekte hiç açılmaz.</remarks>
public sealed class MyProfileReader(TenantDbContext db) : IMyProfileReader
{
    public async Task<MyProfileDto> ReadAsync(string companyName, int employeeId, CancellationToken cancellationToken) =>
        await db.Set<Employee>().AsNoTracking()
            .Where(e => e.Id == employeeId)
            .Select(e => new MyProfileDto(companyName, e.FirstName, e.LastName, e.JobTitle, e.HireDate))
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Personel bulunamadı.");
}
