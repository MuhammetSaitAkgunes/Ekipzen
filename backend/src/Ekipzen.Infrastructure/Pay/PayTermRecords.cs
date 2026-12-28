using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Pay;

/// <summary>Kural, ücret ve sigorta durumunun ortak yanları: hepsi bir günden başlayarak geçerlidir ve sürümle korunur.</summary>
internal static class PayTermRecords
{
    /// <summary>Kişi kaydın şu anki halini mi gördü? Yeni kayıtta ikisi de yoktur.</summary>
    /// <param name="stored">Ayın kaydı; yoksa boş.</param>
    /// <param name="version">Kişinin gördüğü sürüm; yeni kayıtta boş.</param>
    public static bool IsRead(this IPayTerm? stored, byte[]? version) =>
        stored is null ? version is null : version is not null && stored.Version.AsSpan().SequenceEqual(version);

    /// <summary>Ayın kaydını yazar: varsa düzeltir, yoksa ekler. Yanıtı ulaşmayan istek yeniden gelirse ikinci kez yazmaz.</summary>
    /// <param name="db">Firmanın veritabanı.</param>
    /// <param name="find">Ayın kaydını okur.</param>
    /// <param name="version">Kişinin gördüğü sürüm; yeni kayıtta boş.</param>
    /// <param name="isWritten">Kayıtta zaten bu gönderimin değerleri mi var?</param>
    /// <param name="write">Değerleri kayda yazar; kayıt yoksa yenisini bağlama ekler.</param>
    /// <param name="changed">Kayıt başkasınca değişmişse atılacak hata; kaydın durup durmadığını alır.</param>
    /// <param name="cancellationToken">İptal.</param>
    /// <exception cref="ConflictException">Kayıt okunduktan sonra değişmiş.</exception>
    public static async Task SaveTermAsync<T>(
        this TenantDbContext db, Func<Task<T?>> find, byte[]? version, Func<T, bool> isWritten, Action<T?> write,
        Func<bool, ConflictException> changed, CancellationToken cancellationToken)
        where T : class, IPayTerm
    {
        var term = await find();
        if (term is not null && isWritten(term))
        {
            return;
        }

        if (!term.IsRead(version))
        {
            throw changed(term is not null);
        }

        write(term);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlErrors.IsDuplicateKey(ex))
        {
            // Okuma ile yazma arasına giren istek bu gönderimin kendisi olabilir.
            db.ChangeTracker.Clear();
            term = await find();
            if (term is null || !isWritten(term))
            {
                throw changed(term is not null);
            }
        }
    }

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

    /// <summary>Kişinin kaydı ayın ilk gününden, ay içinde dönende bir de yeniden işe giriş gününden başlar.</summary>
    /// <exception cref="ValidationException">Gün bunlardan biri değil.</exception>
    public static void EnsureStartsPeriod(this IReadOnlyList<EmploymentPeriod> periods, DateOnly effectiveFrom)
    {
        if (effectiveFrom.Day != 1 && !periods.Skip(1).Any(period => period.Start == effectiveFrom))
        {
            throw new ValidationException([new ValidationFailure(
                nameof(IPayTerm.EffectiveFrom), "Geçerlilik ayın ilk gününden ya da yeniden işe giriş gününden başlar.")]);
        }
    }

    /// <summary>Kişinin yeniden işe alınışları, en yenisi önce.</summary>
    public static IReadOnlyList<RehireDto> Rehires(this IReadOnlyList<EmploymentPeriod> periods) =>
        [.. periods.Skip(1).Reverse().Select(period => new RehireDto(period.Start, PayTerms.TermsFrom(periods, period)))];

    /// <returns>Kişinin bütün çalışma dönemleri, eskiden yeniye.</returns>
    /// <exception cref="NotFoundException">Personel bu firmada yok.</exception>
    public static async Task<IReadOnlyList<EmploymentPeriod>> ReadPeriodsAsync(
        this TenantDbContext db, int employeeId, CancellationToken cancellationToken)
    {
        var employee = await db.Set<Employee>().AsNoTracking().Include(e => e.PastEmployments)
            .FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken)
            ?? throw new NotFoundException("Personel bulunamadı.");
        return EmploymentPeriod.Of(employee);
    }
}
