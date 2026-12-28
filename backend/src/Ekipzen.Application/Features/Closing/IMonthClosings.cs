using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Application.Features.Closing;

/// <summary>Ayların kapanış durumu ve kontrol listesi.</summary>
public interface IMonthClosingReader
{
    /// <returns>Yılın on iki ayı.</returns>
    Task<IReadOnlyList<MonthStateDto>> OfYearAsync(int year, CancellationToken cancellationToken);

    Task<MonthClosingDto> OfMonthAsync(TimesheetMonth month, CancellationToken cancellationToken);

    /// <returns>Kişinin kartına göre çalıştığı ama donmuş kaydında olmadığı kapalı ayların ilk günleri, eskiden yeniye.</returns>
    /// <exception cref="NotFoundException">Personel bu firmada yok.</exception>
    Task<IReadOnlyList<DateOnly>> LeftOutOfAsync(int employeeId, CancellationToken cancellationToken);
}

/// <summary>
/// Ayı kapatır ve geri açar. İkisi de aya yazan bütün işlemleri bekletir: ay okunurken arasına değişiklik giremez.
/// </summary>
public interface IMonthClosingStore
{
    /// <param name="month">Kapatılacak ay.</param>
    /// <param name="requestId">Aynı gönderim yinelenirse ay ikinci kez kapatılmaz.</param>
    /// <param name="fingerprint">Onaylanan listenin <see cref="MonthClosingDto.Fingerprint"/> değeri.</param>
    /// <param name="cancellationToken">İptal.</param>
    /// <exception cref="ConflictException">Ay zaten kapalı, engelleyen kayıt var ya da sayılar ekrandakinden farklı.</exception>
    Task CloseAsync(TimesheetMonth month, Guid requestId, string fingerprint, CancellationToken cancellationToken);

    /// <param name="month">Açılacak ay.</param>
    /// <param name="closingId">Ekranda görülen kapanış.</param>
    /// <param name="reason">Gerekçe; kapanışla birlikte saklanır, silinmez.</param>
    /// <param name="cancellationToken">İptal.</param>
    /// <exception cref="NotFoundException">Bu ayın böyle bir kapanışı yok.</exception>
    /// <exception cref="ConflictException">Kapanışı başkası daha önce geri açmış.</exception>
    Task ReopenAsync(TimesheetMonth month, int closingId, string reason, CancellationToken cancellationToken);
}
