using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Domain.Closing;

/// <summary>
/// Kapanmış bir ayın donmuş hali. Dosya üreten ve bordroyu hesaplayan kod ayı yalnız buradan okur; canlı puantajı, ücreti
/// ve kuralı okumaz: onlar kapanıştan sonra değişebilir.
/// </summary>
/// <param name="ClosingId">Hangi kapanış. Ay açılıp yeniden kapatılınca değişir.</param>
/// <param name="Employments">O ay çalışılan dönemler. Ay içinde çıkıp yeniden giren kişinin iki satırı vardır.</param>
public sealed record ClosedMonth(
    int ClosingId, TimesheetMonth Month, DateTime ClosedAtUtc, IReadOnlyList<ClosedEmployment> Employments);

/// <summary>Bir personelin bir çalışma döneminin donmuş ayı.</summary>
/// <remarks>Biçimi veritabanında kalıcıdır (<c>DonmusKaydinBicimi_Degismez</c> testi): alan silinmez, adı değişmez, yeni alan boş olabilir.</remarks>
public sealed record ClosedEmployment
{
    public required int EmployeeId { get; init; }

    /// <summary>Ayın ilk günü.</summary>
    public required DateOnly Month { get; init; }

    /// <summary>Dönemin işe giriş günü; ayın içinde olmayabilir.</summary>
    public required DateOnly HiredOn { get; init; }

    /// <summary>Son çalışma günü, yalnız bu ayın içindeyse. Sonraki bir ayda ayrılan bu ayda çalışıyordur.</summary>
    public required DateOnly? LeftOn { get; init; }

    /// <summary>Bu ay ayrılanın nedeninin kodu (<see cref="TerminationReasons"/>); yazılmamışsa boş.</summary>
    public required string? TerminationReason { get; init; }

    /// <summary>Kartta seçilmemişse boş; hesap tam süreli sayar.</summary>
    public required WorkType? WorkType { get; init; }

    /// <summary>Ayın her günü. Öteki dönemin günleri <see cref="TimesheetDayKind.OutsideEmployment"/> görünür.</summary>
    public required IReadOnlyList<TimesheetDay> Days { get; init; }

    /// <summary>Yalnız bu dönemin toplamları: prim günü, çalışılan gün, eksik gün ve nedeni, yemek günü, fazla çalışma.</summary>
    public required TimesheetTotals Totals { get; init; }

    /// <summary>Tam ayın ücreti, net ya da brüt; girilmemişse boş.</summary>
    public required WageTerms? Wage { get; init; }

    /// <summary>Uygulanan hesap değerleri ve kaynakları; bordroya <see cref="PayRates.Restore"/> ile verilir.</summary>
    public required IReadOnlyList<AppliedRate> Rates { get; init; }

    /// <summary>Aylık ücrete eklenen kazançlar (<see cref="ExtraPay"/>).</summary>
    public required IReadOnlyList<PayLine> ExtraPay { get; init; }

    /// <summary>Bir satırın tutarı bulunamadıysa boş.</summary>
    public required decimal? ExtraPayTotal { get; init; }

    public required IReadOnlyList<PayNotice> PayNotices { get; init; }

    /// <summary>Sigortalılık; bu ve sonraki üç alan bilinmiyorsa boştur, varsayılmaz.</summary>
    public required InsuranceStatus? Insurance { get; init; }

    /// <summary>Prim teşvikinin kanun numarası (<see cref="InsuranceIncentives"/>).</summary>
    public required string? Incentive { get; init; }

    public required DisabilityDegree? Disability { get; init; }

    public required bool? AppliesMinimumWageExemption { get; init; }

    /// <summary>Record'un kendi metni bütün alanları yazar; ücret ve sağlık bilgisi günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(ClosedEmployment);
}

/// <summary>Bir personelin donmuş ayı: puantaj ekranının gösterdiği bütünü ve dönem dönem ayrılmış hali.</summary>
/// <param name="Days">Ayın her günü, dönemler birlikte.</param>
/// <param name="Totals">Dönemlerin birlikte toplamı.</param>
/// <param name="Issues">Kapanışta duran uyarılar.</param>
/// <param name="Employments">Ayda çalışılan dönemler, eskiden yeniye.</param>
public sealed record ClosedPerson(
    IReadOnlyList<TimesheetDay> Days, TimesheetTotals Totals, IReadOnlyList<TimesheetIssue> Issues,
    IReadOnlyList<ClosedEmployment> Employments)
{
    public override string ToString() => nameof(ClosedPerson);
}
