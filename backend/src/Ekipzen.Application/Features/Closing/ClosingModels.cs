using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Application.Features.Closing;

public enum MonthState
{
    /// <summary>Ay bitmeden kapatılamaz.</summary>
    NotFinished,

    Open,

    /// <summary>Kapatılmış, sonra geri açılmış; yeniden onaylanması gerekir.</summary>
    Reopened,

    Closed,
}

/// <summary>Yılın bir ayı.</summary>
/// <param name="ClosedAtUtc">Yürürlükteki kapanış; ay açıksa boş.</param>
public sealed record MonthStateDto(int Month, MonthState State, DateTime? ClosedAtUtc, string? ClosedBy);

/// <summary>Bir ayın kapanış ekranı: durumu, kontrol listesi, girenler ve çıkanlar, geçmişi.</summary>
/// <remarks>Ay kapalıysa liste ve hareketler donmuş kayıttan çıkar; belgeler donmadığı için yalnız açık ayda listelenir.</remarks>
/// <param name="State">Ayın durumu.</param>
/// <param name="People">Donacak ya da donmuş kişi sayısı.</param>
/// <param name="Fingerprint">
/// Listenin dayandığı sayıların özeti. Kapatma isteğiyle geri gelir: onaylanan, ekranda görülen aydır. Ay kapatılamıyorsa boş.
/// </param>
/// <param name="Items">Önce kapanışı engelleyenler, sonra uyarılar.</param>
/// <param name="Movements">Ay içinde işe girenler ve ayrılanlar.</param>
/// <param name="LaterChanges">Kapanıştan sonra kartlarda değişen ama donmuş ayı değiştirmeyenler.</param>
/// <param name="History">Ayın bütün kapanışları, yeniden eskiye.</param>
public sealed record MonthClosingDto(
    MonthState State, int People, string? Fingerprint, IReadOnlyList<ClosingItemDto> Items, IReadOnlyList<MovementDto> Movements,
    IReadOnlyList<LaterChangeDto> LaterChanges, IReadOnlyList<ClosingRecordDto> History)
{
    public override string ToString() => nameof(MonthClosingDto);
}

/// <param name="Person">Bütün firmayı ilgilendiren satırda boş.</param>
public sealed record ClosingItemDto(
    ClosingPersonDto? Person, TimesheetIssueKind? Issue, PayNotice? Notice, ClosingGap? Gap, DateOnly? Date, int? Count,
    bool IsBlocker)
{
    /// <summary>Record'un kendi metni bütün alanları yazar; izin ve ücret eksiği adla birlikte günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(ClosingItemDto);
}

public sealed record ClosingPersonDto(int Id, string FirstName, string LastName)
{
    public override string ToString() => $"{nameof(ClosingPersonDto)} {Id}";
}

/// <param name="HiredOn">Ay içindeyse dolu.</param>
/// <param name="LeftOn">Ay içindeyse son çalışma günü.</param>
public sealed record MovementDto(ClosingPersonDto Person, DateOnly? HiredOn, DateOnly? LeftOn);

public enum LaterChange
{
    /// <summary>Kartına göre o ay çalışıyor ama donmuş ayda yok.</summary>
    EmployeeAdded,

    /// <summary>Giriş, o ayın günlerini değiştirmeden başka bir aya düzeltildi.</summary>
    HireDateChanged,

    TerminationReasonChanged,

    WorkTypeChanged,
}

public sealed record LaterChangeDto(ClosingPersonDto Person, LaterChange Change);

/// <summary>Bir kapanış ve olduysa geri açılışı.</summary>
/// <param name="Id">Geri açarken geri gönderilir; arada yeniden kapatılmış bir ay yanlışlıkla açılmaz.</param>
/// <param name="People">Donan kişi sayısı.</param>
/// <param name="Reopening">Kapanış yürürlükteyse boş.</param>
public sealed record ClosingRecordDto(int Id, DateTime ClosedAtUtc, string ClosedBy, int People, ReopeningDto? Reopening);

public sealed record ReopeningDto(DateTime AtUtc, string By, AccessRole Role, string Reason)
{
    public override string ToString() => nameof(ReopeningDto);
}
