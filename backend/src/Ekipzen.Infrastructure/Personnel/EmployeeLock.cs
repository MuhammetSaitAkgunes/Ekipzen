using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Closing;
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
        await db.ShareMonthsAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM Employees WITH (UPDLOCK) WHERE Id = {employeeId}", cancellationToken);
        await db.EnsureEmployeeAsync(employeeId, cancellationToken);
        return transaction;
    }

    /// <summary>
    /// İşlem açar ve firmanın bütün personelini onun sonuna kadar kilitler: toplu yazan işlem kimi değiştireceğine karar
    /// verdikten sonra kart, ücret ve izin değişmez. Aynı firmada iki toplu işlem birbirini bekler.
    /// </summary>
    /// <exception cref="ConflictException">Başka bir toplu işlem sürüyor.</exception>
    public static async Task<IDbContextTransaction> LockAllEmployeesAsync(
        this TenantDbContext db, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.ShareMonthsAsync(cancellationToken);

        // Boş firmada kilitlenecek satır yoktur; aynı liste iki kez eklenmesin diye ayrıca sıra beklenir.
        await db.AcquireAsync(
            "Ekipzen.EmployeeImport", "Exclusive", "Şu anda başka bir personel aktarımı sürüyor. Biraz sonra yeniden deneyin.", cancellationToken);

        // İndeks yazılmazsa SQL Server en dar olanı okuyup yalnız onu kilitler; tek kişilik işlemler ise kartın kendi satırında bekler.
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM Employees WITH (UPDLOCK, INDEX(PK_Employees))", cancellationToken);
        return transaction;
    }

    /// <summary>
    /// Kilit altındaki yeni kaydı yazar. Kilit yalnız aynı personeli bekletir: aynı gönderim numarası tam o anda başka bir
    /// personele yazılırsa ikincisi benzersiz indekse takılır.
    /// </summary>
    /// <param name="db">Firmanın veritabanı.</param>
    /// <param name="refuseSubmitted">Gönderim numarasını yeniden arar; başka personelde bulunca kendi çakışma hatasını atar.</param>
    /// <param name="cancellationToken">İptal.</param>
    public static async Task SaveNewAsync(
        this TenantDbContext db, Func<Task> refuseSubmitted, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsDuplicateKey(ex))
        {
            db.ChangeTracker.Clear();
            await refuseSubmitted();
            throw;
        }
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
