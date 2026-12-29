namespace Ekipzen.Application.Features.Reminders;

/// <summary>Bir firmada bugün bekleyen işler. İlk üçü firmanın, <see cref="Payrolls"/> müşavirin işidir.</summary>
/// <param name="Months">Bitmiş ama kapatılmamış aylar, eskiden yeniye.</param>
/// <param name="Expired">Süresi dolmuş belgeler, en eskisi önce.</param>
/// <param name="Missing">Dosyada hiç olmayan zorunlu belgeler, personel personel.</param>
/// <param name="Payrolls">Kapanmış ama bordrosu onaylanmamış aylar, eskiden yeniye.</param>
public sealed record PendingWork(
    IReadOnlyList<AwaitedMonth> Months,
    IReadOnlyList<PendingDocument> Expired,
    IReadOnlyList<PendingDocument> Missing,
    IReadOnlyList<AwaitedPayroll> Payrolls)
{
    /// <summary>
    /// Süresi yaklaşan belgeler. Yalnız kendiliğinden giden hatırlatma doldurur: panel ve elle hatırlatma dolmamış belgeyi beklemez.
    /// </summary>
    public IReadOnlyList<PendingDocument> Approaching { get; init; } = [];

    /// <summary>Onayı bekleyen ve hesaplanabilen aylardan en son kapatılanının kapanış anı; öyle ay yoksa boş.</summary>
    public DateTime? LastClosingUtc { get; init; }

    /// <summary>Firmaya hatırlatılacak bir şey var mı? Bordro onayı firmadan beklenmez.</summary>
    public bool ConcernsCompany => Months.Count + Expired.Count + Approaching.Count + Missing.Count > 0;

    public override string ToString() => nameof(PendingWork);
}

/// <param name="Month">Ayın ilk günü.</param>
/// <param name="IsReopened">Kapatılmış, sonra geri açılmış; yeniden onaylanması gerekir.</param>
public sealed record AwaitedMonth(DateOnly Month, bool IsReopened);

/// <param name="Month">Ayın ilk günü.</param>
/// <param name="CanBeCalculated">Ayın kanuni tutarları kesinleşmemişse <c>false</c>; bordro henüz onaylanamaz.</param>
public sealed record AwaitedPayroll(DateOnly Month, bool CanBeCalculated);

/// <param name="ExpiresOn">Eksik belgede boş.</param>
public sealed record PendingDocument(int EmployeeId, string EmployeeName, string TypeCode, DateOnly? ExpiresOn = null)
{
    public override string ToString() => $"{nameof(PendingDocument)} {EmployeeId}";
}

/// <summary>Yapılmış bir hatırlatma.</summary>
/// <param name="RemindedBy">Elle hatırlatan müşavir. Boşsa kendiliğinden gitmiştir.</param>
/// <param name="Recipients">E-postanın gideceği yetkili sayısı. Gönderilen ve gönderilemeyenin dışında kalanın sonucu bilinmiyor.</param>
/// <param name="HasWhatsApp">WhatsApp metni hazırlandı; gönderilip gönderilmediğini Ekipzen bilmez.</param>
public sealed record ReminderDto(
    DateTime RemindedAtUtc, string? RemindedBy, int Recipients, int EmailsSent, int EmailsFailed, bool HasWhatsApp);

/// <param name="LastReminder">Elle ya da kendiliğinden, en son yapılan. Firmaya hiç hatırlatma yapılmadıysa boş.</param>
public sealed record CompanyStatus(PendingWork Work, ReminderDto? LastReminder);

public interface ICompanyStatusReader
{
    /// <summary>Seçili firmanın bekleyen işleri ve son hatırlatması. Şifreli hiçbir kaydı açmaz.</summary>
    Task<CompanyStatus> ReadAsync(CancellationToken cancellationToken);

    /// <summary>Yalnız bekleyen işler.</summary>
    /// <param name="today">Türkiye'deki tarih.</param>
    /// <param name="cancellationToken">İstek bırakılınca iptal olur.</param>
    Task<PendingWork> ReadPendingAsync(DateOnly today, CancellationToken cancellationToken);
}
