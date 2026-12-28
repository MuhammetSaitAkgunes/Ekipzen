using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Pay;

/// <summary>Kural ile ücretin ortak yanları: ikisi de ay başından geçerlidir ve sürümle korunur.</summary>
internal static class PayTermRecords
{
    /// <summary>Kişi kaydın şu anki halini mi gördü? Yeni kayıtta ikisi de yoktur.</summary>
    /// <param name="stored">Ayın kaydı; yoksa boş.</param>
    /// <param name="version">Kişinin gördüğü sürüm; yeni kayıtta boş.</param>
    public static bool IsRead(this IPayTerm? stored, byte[]? version) =>
        stored is null ? version is null : version is not null && stored.Version.AsSpan().SequenceEqual(version);

    /// <summary>Kaydı siler. Aynı anda silen iki istek de başarılıdır; araya düzeltme girdiyse silinmez.</summary>
    /// <param name="db">Firmanın veritabanı.</param>
    /// <param name="find">Ayın kaydını okur.</param>
    /// <param name="version">Kişinin gördüğü sürüm.</param>
    /// <param name="changed">Kayıt değişmişse atılacak hata.</param>
    /// <param name="cancellationToken">İptal.</param>
    /// <exception cref="ConflictException">Kayıt okunduktan sonra değişmiş.</exception>
    public static async Task DeleteTermAsync<T>(
        this TenantDbContext db, Func<Task<T?>> find, byte[] version, Func<bool, ConflictException> changed,
        CancellationToken cancellationToken)
        where T : class, IPayTerm
    {
        if (await find() is not { } term)
        {
            return;
        }

        if (!term.IsRead(version))
        {
            throw changed(true);
        }

        db.Remove(term);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            if (await find() is not null)
            {
                throw changed(true);
            }
        }
    }

    /// <exception cref="NotFoundException">Personel bu firmada yok.</exception>
    public static async Task<DateOnly> ReadContractStartAsync(
        this TenantDbContext db, int employeeId, DateOnly month, CancellationToken cancellationToken)
    {
        var employee = await db.Set<Employee>().AsNoTracking().Include(e => e.PastEmployments)
            .FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken)
            ?? throw new NotFoundException("Personel bulunamadı.");
        return PayTerms.ContractStart(EmploymentPeriod.Of(employee), month);
    }
}
