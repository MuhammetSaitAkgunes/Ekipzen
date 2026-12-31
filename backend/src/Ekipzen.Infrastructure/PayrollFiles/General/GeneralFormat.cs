using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Common;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Spreadsheets;

namespace Ekipzen.Infrastructure.PayrollFiles.General;

/// <summary>
/// Hiçbir programa bağlı olmayan Excel: başka bir program kullanan müşavir girişini buradan yapar. Hiçbir alanı zorunlu
/// tutmaz, eksik olan boş görünür.
/// </summary>
public sealed class GeneralFormat : IPayrollFileFormat
{
    private const decimal MinutesInHour = 60m;

    private static readonly Column<EmployeeFileRow>[] EmployeeColumns =
    [
        new("Ad", 18, r => OutputCell.Of(r.Card.FirstName)),
        new("Soyad", 18, r => OutputCell.Of(r.Card.LastName)),
        new("TC kimlik no", 14, r => OutputCell.Of(r.Card.NationalId)),
        new("İşe giriş", 12, r => OutputCell.Of(r.Card.HireDate)),
        new("Son çalışma günü", 16, r => OutputCell.Of(r.Card.TerminationDate)),
        new("SGK ayrılış nedeni", 40, r => OutputCell.Of(NameOf(TerminationReasons.All, r.Card.TerminationReason))),
        .. WageColumns<EmployeeFileRow>(r => r.Wage),
        new("Doğum tarihi", 12, r => OutputCell.Of(r.Card.BirthDate)),
        new("Cinsiyet", 10, r => OutputCell.Of(r.Card.Gender is { } gender ? GeneralWords.Of(gender) : null)),
        new("Öğrenim durumu", 20, r => OutputCell.Of(r.Card.EducationLevel is { } level ? GeneralWords.Of(level) : null)),
        new("Görev", 22, r => OutputCell.Of(r.Card.JobTitle)),
        new("Bölüm", 18, r => OutputCell.Of(r.Card.Department)),
        new("SGK meslek kodu", 16, r => OutputCell.Of(r.Card.OccupationCode)),
        new("Sözleşme türü", 16, r => OutputCell.Of(r.Card.ContractType is { } type ? GeneralWords.Of(type) : null)),
        new("Çalışma şekli", 14, r => OutputCell.Of(r.Card.WorkType is { } type ? GeneralWords.Of(type) : null)),
        .. StatusColumns<EmployeeFileRow>(r => r.Status),
        new("SGK sicil no", 16, r => OutputCell.Of(r.Card.InsuranceNumber)),
        new("IBAN", 30, r => OutputCell.Of(r.Card.Iban)),
        new("Banka", 20, r => OutputCell.Of(r.Card.BankName)),
        new("Banka şubesi", 16, r => OutputCell.Of(r.Card.BankBranch)),
        new("Hesap no", 20, r => OutputCell.Of(r.Card.BankAccountNumber)),
        new("Telefon", 18, r => OutputCell.Of(r.Card.Phone)),
        new("E-posta", 26, r => OutputCell.Of(r.Card.Email)),
        new("Adres", 40, r => OutputCell.Of(r.Card.Address)),
    ];

    private static readonly Column<TimesheetFileRow>[] TotalColumns =
    [
        .. PersonColumns,
        new("SGK ayrılış nedeni", 40, r => OutputCell.Of(NameOf(TerminationReasons.All, r.Card.TerminationReason))),
        new("Prim günü", 11, r => OutputCell.Of(r.Totals.PremiumDays)),
        new("Çalışılan gün", 13, r => OutputCell.Of(r.Totals.WorkedDays)),
        new("Hafta tatili", 12, r => OutputCell.Of(r.Totals.WeeklyRestDays)),
        new("Çalışılmayan gün", 16, r => OutputCell.Of(r.Totals.OffDays)),
        new("Resmî tatil", 11, r => OutputCell.Of(r.Totals.HolidayDays)),
        new("Yıllık izin", 11, r => OutputCell.Of(r.Totals.AnnualLeaveDays)),
        new("Diğer ücretli izin", 17, r => OutputCell.Of(r.Totals.OtherPaidLeaveDays)),
        new("Eksik gün", 10, r => OutputCell.Of(r.Totals.MissingDays)),
        new("Eksik gün nedenleri", 40, r => OutputCell.Of(MissingReasons(r.Totals))),
        new("SGK eksik gün kodu", 19, r => OutputCell.Of(MissingReasonCodes.Of(r.Totals))),
        new("Fazla çalışma (saat)", 20, r => Hours(r.Totals.OvertimeMinutes)),
        new("Fazla süreli çalışma (saat)", 26, r => Hours(r.Totals.ExtraHoursMinutes)),
        new("Hafta tatilinde çalışma (gün)", 28, r => OutputCell.Of(r.Totals.RestDayWorkDays)),
        new("Hafta tatilinde çalışma (saat)", 29, r => Hours(r.Totals.RestDayWorkMinutes)),
        new("Resmî tatilde çalışma (gün)", 27, r => OutputCell.Of(r.Totals.HolidayWorkDays - (r.Totals.HolidayWorkHalfDays / 2m))),
        new("Resmî tatilde çalışma (saat)", 28, r => Hours(r.Totals.HolidayWorkMinutes)),
        new("Yemek günü", 12, r => OutputCell.Of(r.Totals.MealDays)),
        .. WageColumns<TimesheetFileRow>(r => r.Wage),
        .. StatusColumns<TimesheetFileRow>(r => r.Status),
    ];

    private static readonly Column<ExtraPayRow>[] ExtraPayColumns =
    [
        .. PersonColumns.Select(c => new Column<ExtraPayRow>(c.Title, c.Width, r => c.Value(r.Person))),
        new("Kalem", 26, r => OutputCell.Of(GeneralWords.Of(r.Line.Rate.Item).Name)),
        new("Miktar", 10, r => OutputCell.Of(r.Line.Quantity)),
        new("Birim", 8, r => OutputCell.Of(GeneralWords.Of(r.Line.Rate.Item).Unit)),
        new("Uygulanan oran ya da tutar", 27, r => OutputCell.Of(r.Line.Rate.Value)),
        new("Neyin katı", 16, r => OutputCell.Of(GeneralWords.Of(r.Line.Rate.Item).Base)),
        new("Kaynağı", 14, r => OutputCell.Of(GeneralWords.Of(r.Line.Rate.Source))),
        new("Tutar", 13, r => OutputCell.Amount(r.Line.Amount)),
    ];

    private static readonly Dictionary<TimesheetDayKind, string> Marks =
        GeneralWords.Days.ToDictionary(day => day.Kind, day => day.Mark);

    public string Code => "general";

    public string Name => "Genel Excel";

    public SpreadsheetKind Kind => SpreadsheetKind.Xlsx;

    private static Column<TimesheetFileRow>[] PersonColumns =>
    [
        new("Ad", 18, r => OutputCell.Of(r.Card.FirstName)),
        new("Soyad", 18, r => OutputCell.Of(r.Card.LastName)),
        new("TC kimlik no", 14, r => OutputCell.Of(r.Card.NationalId)),
        new("İşe giriş", 12, r => OutputCell.Of(r.Card.HireDate)),
        new("Son çalışma günü", 16, r => OutputCell.Of(r.Card.TerminationDate)),
    ];

    public FileRowCheck Check(EmployeeFileRow row) => new([], [.. BlankNotes(row.Card, row.Wage, row.Status)]);

    public FileRowCheck Check(TimesheetFileRow row)
    {
        (string Note, bool Applies)[] notes =
        [
            ("Kısmi süreli çalışanın prim günü hesaplanmaz, boş gider.", row.Totals.PremiumDays is null),
            ("SGK eksik gün kodu bilinmiyor, boş gider; nedeni adıyla yazılır.", MissingReasonCodes.IsUnknown(row.Totals)),
            ("Tatil çalışmasının günlük süreyi aşan kısmı fazla çalışma yazılmamış; ek kazançta yoktur.",
                row.Totals.RestWorkExcessMinutes > 0),
            ("Ek kazancın tutarı hesaplanamadı; miktarı ve oranı yazılır, tutarı boş gider.",
                row.ExtraPay.Any(line => line.Amount is null)),
        ];
        return new([], [.. BlankNotes(row.Card, row.Wage, row.Status), .. notes.Where(n => n.Applies).Select(n => n.Note)]);
    }

    public byte[] Write(EmployeeFileData data) =>
        XlsxWriter.Write(Table("Personel", data.CompanyName, data.Month, EmployeeColumns, data.Rows));

    public byte[] Write(TimesheetFileData data)
    {
        Column<TimesheetFileRow>[] days =
        [
            .. PersonColumns,
            .. data.Month.Days.Select((date, index) =>
                new Column<TimesheetFileRow>(date.ToString("d ddd", TurkishText.Culture), 7, r => OutputCell.Of(Marks[r.Days[index].Kind]))),
        ];
        return XlsxWriter.Write(
            Table("Ay toplamları", data.CompanyName, data.Month, TotalColumns, data.Rows),
            Table("Günler", data.CompanyName, data.Month, days, data.Rows),
            Table("Ek kazançlar", data.CompanyName, data.Month, ExtraPayColumns,
                [.. data.Rows.SelectMany(row => row.ExtraPay.Select(line => new ExtraPayRow(row, line)))]),
            Legend());
    }

    private static OutputSheet Table<T>(
        string name, string company, TimesheetMonth month, Column<T>[] columns, IReadOnlyList<T> rows) => new(name,
    [
        [OutputCell.Header($"{company} · {month.First.ToString("MMMM yyyy", TurkishText.Culture)}")],
        [.. columns.Select(column => OutputCell.Header(column.Title))],
        .. rows.Select(row => columns.Select(column => column.Value(row)).ToList()),
    ])
    {
        ColumnWidths = [.. columns.Select(column => column.Width)],
        FrozenRows = 2,
    };

    private static OutputSheet Legend() => new("Açıklama",
    [
        [OutputCell.Header("Kısaltma"), OutputCell.Header("Anlamı")],
        .. GeneralWords.Days.Where(day => day.Kind != TimesheetDayKind.Unknown)
            .Select(day => (IReadOnlyList<OutputCell>)[OutputCell.Of(day.Mark), OutputCell.Of(day.Meaning)]),
        [],
        [OutputCell.Of("Prim günü"), OutputCell.Of("SGK'ya bildirilecek gün. Kısmi süreli çalışanda hesaplanmaz, boş gelir.")],
        [OutputCell.Of("SGK eksik gün kodu"), OutputCell.Of("Birden çok neden varsa 12. \"Diğer\" nedeninin kodu kaynaklarda farklı olduğu için boş bırakılır.")],
        [OutputCell.Of("Yemek günü"), OutputCell.Of("Yazılmamışsa çalışılan gün sayısıdır.")],
        [OutputCell.Of("Ek kazançlar"), OutputCell.Of("Firmanın uyguladığı oranla, aylık ücrete eklenen tutar. Yemek dışında net/brüt, kişinin ücretininkiyle aynıdır.")],
        [OutputCell.Of("Ücret"), OutputCell.Of("Ay için kararlaştırılan ücret. Fazla çalışma, tatil çalışması ve kesintiler içinde değildir.")],
    ])
    {
        ColumnWidths = [22, 100],
        FrozenRows = 1,
    };

    private static IEnumerable<string> BlankNotes(EmployeeCard card, WageTerms? wage, PayrollStatusValues? status)
    {
        (string Problem, bool Applies)[] blanks =
        [
            ("TC kimlik no girilmemiş", card.NationalId is null),
            ("Ücret yok ya da okunamıyor", wage is null),
            ("Sigorta ve vergi durumu yok ya da okunamıyor", status is null),
            ("Sigorta durumu girilmemiş", status is { Insurance: null }),
            ("Teşvik kanun no girilmemiş", status is { Incentive: null }),
            ("Engellilik derecesi girilmemiş", status is { Disability: null }),
            ("Asgari ücret istisnası girilmemiş", status is { AppliesMinimumWageExemption: null }),
            ("SGK ayrılış nedeni girilmemiş", card is { TerminationDate: not null, TerminationReason: null }),
        ];
        return blanks.Where(b => b.Applies).Select(b => $"{b.Problem}, boş gider.");
    }

    private static Column<T>[] WageColumns<T>(Func<T, WageTerms?> wageOf) =>
    [
        new("Aylık ücret", 13, r => OutputCell.Amount(wageOf(r)?.Amount)),
        new("Net/brüt", 10, r => OutputCell.Of(wageOf(r) is { } wage ? GeneralWords.Of(wage.Basis) : null)),
    ];

    private static Column<T>[] StatusColumns<T>(Func<T, PayrollStatusValues?> statusOf) =>
    [
        new("Sigorta durumu", 24, r => OutputCell.Of(statusOf(r)?.Insurance is { } insurance ? GeneralWords.Of(insurance) : null)),
        new("Teşvik kanun no", 40, r => OutputCell.Of(IncentiveOf(statusOf(r)?.Incentive))),
        new("Engellilik derecesi", 18, r => OutputCell.Of(statusOf(r)?.Disability is { } degree ? GeneralWords.Of(degree) : null)),
        new("Asgari ücret vergi istisnası bu işyerinde", 40,
            r => OutputCell.Of(statusOf(r)?.AppliesMinimumWageExemption is { } applies ? GeneralWords.Of(applies) : null)),
    ];

    /// <summary>"Teşvik yok" işareti Ekipzen'indir, numarası dosyada bir kanun sanılırdı.</summary>
    private static string? IncentiveOf(string? code) =>
        code == InsuranceIncentives.None ? "Teşvik yok" : NameOf(InsuranceIncentives.All, code);

    private static string? NameOf(IReadOnlyList<NamedCode> list, string? code) =>
        list.FirstOrDefault(item => item.Code == code) is { } known ? $"{known.Code} - {known.Name}" : code;

    private static string MissingReasons(TimesheetTotals totals) => string.Join(
        ", ", totals.MissingByReason.Select(missing => $"{missing.Days} gün {missing.Reason?.Name ?? "nedeni okunamıyor"}"));

    private static OutputCell Hours(int minutes) => OutputCell.Of(minutes / MinutesInHour);

    private sealed record ExtraPayRow(TimesheetFileRow Person, PayLine Line);

    private sealed record Column<T>(string Title, int Width, Func<T, OutputCell> Value);
}
