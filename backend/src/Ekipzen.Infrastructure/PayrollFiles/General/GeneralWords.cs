using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Infrastructure.PayrollFiles.General;

/// <summary>Seçeneklerin genel Excel'deki adları; ekrandakilerle aynıdır.</summary>
internal static class GeneralWords
{
    /// <summary>Günlerin genel Excel'deki kısaltmaları, açıklamalarıyla. Hiçbir programın kodu değildir.</summary>
    public static IReadOnlyList<(TimesheetDayKind Kind, string Mark, string Meaning)> Days { get; } =
    [
        (TimesheetDayKind.Work, "Ç", "Çalıştı"),
        (TimesheetDayKind.HalfHoliday, "YT", "Yarım gün resmî tatil, yarım gün çalıştı"),
        (TimesheetDayKind.Holiday, "RT", "Resmî tatil"),
        (TimesheetDayKind.WeeklyRest, "HT", "Hafta tatili"),
        (TimesheetDayKind.Off, "BG", "Çalışılmayan ama hafta tatili olmayan gün, ör. cumartesi"),
        (TimesheetDayKind.AnnualLeave, "Yİ", "Yıllık izin"),
        (TimesheetDayKind.PaidLeave, "Üİ", "Diğer ücretli izin"),
        (TimesheetDayKind.Missing, "EG", "Eksik gün: rapor, ücretsiz izin, devamsızlık ya da öteki nedenler"),
        (TimesheetDayKind.OutsideEmployment, "-", "Çalışma döneminin dışında"),
        (TimesheetDayKind.Unknown, "?", "Belirsiz"),
    ];

    public static string Of(Gender gender) => gender == Gender.Female ? "Kadın" : "Erkek";

    public static string Of(WageBasis basis) => basis == WageBasis.Net ? "Net" : "Brüt";

    /// <summary>Ek kazanç kalemi: adı, miktarının birimi ve oranın neyin katı olduğu. Yemekte oran değil günlük tutar yazar.</summary>
    public static (string Name, string Unit, string? Base) Of(PayItem item) => item switch
    {
        PayItem.Overtime => ("Fazla çalışma", "saat", "Saat ücreti"),
        PayItem.ExtraHours => ("Fazla süreli çalışma", "saat", "Saat ücreti"),
        PayItem.RestDayWork => ("Hafta tatilinde çalışma", "gün", "Günlük ücret"),
        PayItem.HolidayWork => ("Resmî tatilde çalışma", "gün", "Günlük ücret"),
        PayItem.DailyMeal => ("Yemek (KDV hariç)", "gün", null),
        _ => throw new ArgumentOutOfRangeException(nameof(item), item, "Ek kazanç kalemi değil."),
    };

    public static string Of(PayRateSource source) => source switch
    {
        PayRateSource.Law => "Yasal değer",
        PayRateSource.Company => "Firma kuralı",
        _ => "Kişi kuralı",
    };

    public static string Of(ContractType type) => type == ContractType.Indefinite ? "Belirsiz süreli" : "Belirli süreli";

    public static string Of(bool answer) => answer ? "Evet" : "Hayır";

    public static string Of(EducationLevel level) => level switch
    {
        EducationLevel.NotLiterate => "Okur yazar değil",
        EducationLevel.PrimarySchool => "İlkokul",
        EducationLevel.MiddleSchool => "Ortaokul",
        EducationLevel.HighSchool => "Lise",
        EducationLevel.College => "Yüksekokul",
        EducationLevel.University => "Üniversite",
        EducationLevel.Masters => "Yüksek lisans",
        EducationLevel.Doctorate => "Doktora",
        _ => "Yüksekokul ya da üniversite (hangisi belirtilmemiş)",
    };

    public static string Of(WorkType type) => type switch
    {
        WorkType.FullTime => "Tam zamanlı",
        WorkType.PartTime => "Kısmi zamanlı",
        _ => "Uzaktan",
    };

    public static string Of(InsuranceStatus status) => status switch
    {
        InsuranceStatus.FullCoverage => "Tüm sigorta kolları",
        InsuranceStatus.SupportPremium => "Emekli (destek primi)",
        InsuranceStatus.ApprenticeOrIntern => "Çırak ya da stajyer",
        _ => "Diğer",
    };

    public static string Of(DisabilityDegree degree) => degree == DisabilityDegree.None ? "Yok" : $"{(int)degree}. derece";
}
