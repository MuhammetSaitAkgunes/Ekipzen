using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ekipzen.Infrastructure.Personnel;

internal static class EmployeeLock
{
    /// <summary>
    /// İşlem açar ve personelin satırını onun sonuna kadar kilitler: aynı personelin kayıtlarına yazan istekler
    /// birbirini bekler, denetim ile yazma arasına başkası giremez.
    /// </summary>
    /// <exception cref="NotFoundException">Personel bu firmada yok.</exception>
    public static async Task<IDbContextTransaction> LockEmployeeAsync(
        this TenantDbContext db, int employeeId, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM Employees WITH (UPDLOCK) WHERE Id = {employeeId}", cancellationToken);
        await db.EnsureEmployeeAsync(employeeId, cancellationToken);
        return transaction;
    }

    /// <exception cref="NotFoundException">Personel bu firmada yok.</exception>
    public static async Task EnsureEmployeeAsync(
        this TenantDbContext db, int employeeId, CancellationToken cancellationToken)
    {
        if (!await db.Set<Employee>().AnyAsync(e => e.Id == employeeId, cancellationToken))
        {
            throw new NotFoundException("Personel bulunamadı.");
        }
    }
}
