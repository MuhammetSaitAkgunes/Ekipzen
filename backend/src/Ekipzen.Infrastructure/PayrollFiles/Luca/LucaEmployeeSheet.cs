using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Spreadsheets;

namespace Ekipzen.Infrastructure.PayrollFiles.Luca;

/// <summary>Personel giriş şablonu: 40 sütun, ilk üç satır başlık, veri dördüncü satırdan.</summary>
internal static class LucaEmployeeSheet
{
    private const int TextWidth = 18;

    /// <summary>Şablondaki sırayla. Karşılığı Ekipzen'de bulunmayan sütun boş yazılır, yeri korunur.</summary>
    private static readonly Column[] Columns =
    [
        new("Personelin Adı", r => OutputCell.Of(r.Card.FirstName), IsRequired: true),
        new("Personelin Soyadı", r => OutputCell.Of(r.Card.LastName), IsRequired: true),
        new("Tc Kimlik Numarası", r => OutputCell.Of(r.Card.NationalId), IsRequired: true),
        new("Ücret", r => OutputCell.Amount(r.Wage?.Amount), IsRequired: true),
        new("Yıl", (_, month) => OutputCell.Of($"{month.Year}"), IsRequired: true),
        new("Ay", (_, month) => OutputCell.Of(LucaWords.MonthName(month.Month)), IsRequired: true),
        new("Nevi", _ => OutputCell.Of(LucaWords.MonthlyWage), IsRequired: true),
        new("Net/Brüt", r => OutputCell.Of(r.Wage is { } wage ? LucaWords.Of(wage.Basis) : null), IsRequired: true),
        new("İşe Giriş Tarihi", r => OutputCell.Of(r.Card.HireDate), IsRequired: true),
        new("Çıkış Tarihi", r => OutputCell.Of(r.Card.TerminationDate)),
        new("SSK Çıkış Nedeni", r => OutputCell.Of(LucaWords.TerminationReason(r.Card.TerminationReason))),
        Empty("İşkur Çıkış Nedeni"),
        new("Öğrenim Durumu", r => OutputCell.Of(r.Card.EducationLevel is { } level ? LucaWords.Of(level) : null), IsRequired: true),
        new("Cinsiyet", r => OutputCell.Of(r.Card.Gender is { } gender ? LucaWords.Of(gender) : null), IsRequired: true),
        Empty("İlk Soyadı"),
        new("Ünvanı", r => OutputCell.Of(r.Card.JobTitle)),
        new("Meslek Kodu/Sigor.Kodu", r => OutputCell.Of(r.Card.OccupationCode)),
        new("Kanun No", r => OutputCell.Of(LucaWords.Law(r.Status?.Incentive))),
        Empty("SSK Grup Kodu"),
        new("Sakatlık Durumu", r => OutputCell.Of(r.Status?.Disability is { } degree ? LucaWords.Of(degree) : null)),
        Empty("Vergi Kimlik Numarası "),
        new("SSK Sicil No", r => OutputCell.Of(r.Card.InsuranceNumber)),
        Empty("Anne Adı"),
        Empty("Baba Adı"),
        Empty("Doğum Yeri"),
        new("Doğum Tarihi", r => OutputCell.Of(r.Card.BirthDate)),
        Empty("Medeni Hali"),
        Empty("Kan Grubu"),
        Empty("Net Ödenecek Hesap Kodu"),
        new("Hesap No", r => OutputCell.Of(r.Card.BankAccountNumber)),
        new("IBAN", r => OutputCell.Of(r.Card.Iban)),
        new("TEL", r => OutputCell.Of(IsMobile(r.Card.Phone) ? null : r.Card.Phone)),
        new("CEP NO", r => OutputCell.Of(IsMobile(r.Card.Phone) ? r.Card.Phone : null)),
        new("E-Posta Bilgileri", r => OutputCell.Of(r.Card.Email)),
        new("Adres", r => OutputCell.Of(r.Card.Address)),
        Empty("İl"),
        Empty("İlçe"),
        Empty("Geçmiş Gelir Vergisi Matrahı"),
        Empty("Fiş Toplamı"),
        Empty("Geçmiş İşyerinde Asg. Ücr. V. Mat."),
    ];

    public static OutputSheet Build(EmployeeFileData data) => new("Sheet1",
    [
        [OutputCell.Header("LUCA Personel Giriş Şablonu")],
        [.. Enumerable.Range(0, Columns.Length).Select(GroupTitle)],
        [.. Columns.Select(column => column.IsRequired ? OutputCell.RequiredHeader(column.Title) : OutputCell.Header(column.Title))],
        .. data.Rows.Select(row => Columns.Select(column => column.Value(row, data.Month)).ToList()),
    ])
    {
        ColumnWidths = [.. Columns.Select(column => Math.Max(TextWidth, column.Title.Length))],
        Merged = [new(0, 0, 39), new(1, 0, 2), new(1, 3, 7), new(1, 8, 33), new(1, 34, 36)],
        FrozenRows = 3,
    };

    /// <remarks>Yıl, ay ve ücret türü her zaman yazılır; ad, soyad ve işe giriş kartta da zorunludur.</remarks>
    public static FileRowCheck Check(EmployeeFileRow row)
    {
        var card = row.Card;
        (string Field, bool Applies)[] missing =
        [
            ("TC kimlik no", card.NationalId is null),
            ("Ücret (yok ya da okunamıyor)", row.Wage is null),
            ("Öğrenim durumu", card.EducationLevel is null),
            ("Öğrenim durumu: yüksekokul mu, üniversite mi seçilmeli", card.EducationLevel == EducationLevel.HigherEducation),
            ("Cinsiyet", card.Gender is null),
        ];
        (string Note, bool Applies)[] notes =
        [
            ("Sigorta ve vergi durumu yok ya da okunamıyor; kanun no ve engellilik derecesi boş gider.", row.Status is null),
            ("Teşvik kanun no girilmemiş, boş gider.", row.Status is { Incentive: null }),
            ("Engellilik derecesi girilmemiş, boş gider.", row.Status is { Disability: null }),
            ("Tüm sigorta kollarına tabi değil. SSK grubu dosyaya yazılmaz, programda seçin.",
                row.Status?.Insurance is InsuranceStatus.SupportPremium or InsuranceStatus.ApprenticeOrIntern or InsuranceStatus.Other),
            ("Ayrılış nedeni girilmemiş, boş gider.", card is { TerminationDate: not null, TerminationReason: null }),
        ];
        return new FileRowCheck(
            [.. missing.Where(m => m.Applies).Select(m => m.Field)], [.. notes.Where(n => n.Applies).Select(n => n.Note)]);
    }

    private static OutputCell GroupTitle(int column) => column switch
    {
        3 => OutputCell.RequiredHeader("Ücret Bilgileri"),
        34 => OutputCell.Header("Adres Bilgileri"),
        _ => OutputCell.Header(string.Empty),
    };

    /// <summary>Türkiye'de cep numaraları 5 ile başlar; önündeki 0, 90 ya da +90 sayılmaz.</summary>
    private static bool IsMobile(string? phone)
    {
        var digits = string.Concat((phone ?? string.Empty).Where(char.IsAsciiDigit)).TrimStart('0');
        return (digits.StartsWith("90", StringComparison.Ordinal) ? digits[2..].TrimStart('0') : digits).StartsWith('5');
    }

    private static Column Empty(string title) => new(title, _ => OutputCell.Of((string?)null));

    private sealed record Column(string Title, Func<EmployeeFileRow, TimesheetMonth, OutputCell> Value, bool IsRequired = false)
    {
        public Column(string title, Func<EmployeeFileRow, OutputCell> value, bool IsRequired = false)
            : this(title, (row, _) => value(row), IsRequired)
        {
        }
    }
}
