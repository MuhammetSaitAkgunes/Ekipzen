using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Infrastructure.PayrollFiles.Luca;

/// <summary>
/// Luca'nın şablonlarına yazılan bütün sözcükler ve kodlar. Yükleme denemesinde yanlış çıkan bir yazım yalnız burada
/// değişir.
/// </summary>
/// <remarks>
/// Öğrenim, derece, net/brüt ve ay adları şablonun kendi seçim listesinden alındı. <see cref="Of(Gender)"/>,
/// <see cref="TerminationReason"/> ve <see cref="Law"/> için şablonda liste yok: yazımları henüz denenmedi.
/// </remarks>
internal static class LucaWords
{
    /// <summary>Aylık ücret. Ekipzen'de başka ücret türü yoktur.</summary>
    public const string MonthlyWage = "AY";

    private static readonly string[] Months =
        ["Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"];

    /// <summary>Denenmedi: medeni hal listesi büyük harfli olduğu için böyle seçildi.</summary>
    public static string Of(Gender gender) => gender == Gender.Female ? "KADIN" : "ERKEK";

    public static string Of(WageBasis basis) => basis == WageBasis.Net ? "NET" : "BRÜT";

    public static string MonthName(int month) => Months[month - 1];

    /// <returns>Hangisi olduğu bilinmeyen yükseköğrenimde boş.</returns>
    public static string? Of(EducationLevel level) => level switch
    {
        EducationLevel.NotLiterate => "Okur yazar değil",
        EducationLevel.PrimarySchool => "İlkokul",
        EducationLevel.MiddleSchool => "Ortaokul",
        EducationLevel.HighSchool => "Lise",
        EducationLevel.College => "Yüksekokul",
        EducationLevel.University => "Üniversite",
        EducationLevel.Masters => "Yüksek Lisans",
        EducationLevel.Doctorate => "Doktora",
        _ => null,
    };

    public static string? Of(DisabilityDegree degree) => degree switch
    {
        DisabilityDegree.First => "1.Derece",
        DisabilityDegree.Second => "2.Derece",
        DisabilityDegree.Third => "3.Derece",
        _ => null,
    };

    /// <summary>Denenmedi: SGK'nın iki haneli kodu olduğu gibi yazılır.</summary>
    public static string? TerminationReason(string? code) => code;

    /// <summary>Denenmedi: beş haneli kanun numarası olduğu gibi yazılır, teşvik yoksa hücre boş kalır.</summary>
    public static string? Law(string? incentive) => incentive == InsuranceIncentives.None ? null : incentive;

    /// <summary>
    /// Günün harfi. Şablonun kendi açıklaması: N normal, T resmî tatil, H hafta tatili, İ izinli, S yıllık izin, R raporlu,
    /// E eksik gün, K yarım gün resmî tatil. Boş hücre de gün sayıldığı için çalışma döneminin dışına çizgi konur.
    /// </summary>
    /// <remarks>Çalışılmayan cumartesi için ayrı harf yoktur, hafta tatili yazılır.</remarks>
    public static string Of(TimesheetDay day) => day.Kind switch
    {
        TimesheetDayKind.Work => "N",
        TimesheetDayKind.HalfHoliday => "K",
        TimesheetDayKind.Holiday => "T",
        TimesheetDayKind.WeeklyRest or TimesheetDayKind.Off => "H",
        TimesheetDayKind.AnnualLeave => "S",
        TimesheetDayKind.PaidLeave => "İ",
        TimesheetDayKind.Missing => day.Reason?.Code == "sick" ? "R" : "E",
        TimesheetDayKind.OutsideEmployment => "-",
        _ => throw new InvalidOperationException("Belirsiz günü olan ay dosyaya yazılmaz."),
    };
}
