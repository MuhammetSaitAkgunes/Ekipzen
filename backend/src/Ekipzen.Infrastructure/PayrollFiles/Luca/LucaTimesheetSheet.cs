using Ekipzen.Application.Common;
using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Spreadsheets;

namespace Ekipzen.Infrastructure.PayrollFiles.Luca;

/// <summary>Ek kazançlı puantaj şablonu: 68 sütun, yedinci-dokuzuncu satırlar başlık, veri onuncu satırdan.</summary>
internal static class LucaTimesheetSheet
{
    private const int DayColumns = 31;
    private const decimal MinutesInHour = 60m;

    private static readonly string[] DayNames = ["Pz", "Pt", "Sa", "Ça", "Pe", "Cu", "Ct"];

    /// <summary>
    /// İkinci-altıncı satırlar, sütun ve metin: işyerinin bilgileri ve gün harflerinin açıklaması. İşyerinin yalnız adı
    /// Ekipzen'dedir, ötekilerin etiketi yazılır.
    /// </summary>
    private static readonly (int Column, string Text)[][] InformationLines =
    [
        [],
        [(0, "Vergi Dairesi: "), (4, "Vergi No: "), (16, "N"), (17, "Normal"), (21, "T"), (22, "Resmi Tatil"), (26, "H"),
            (27, "Hafta Tatili"), (31, "İ"), (32, "İzinli"), (36, "G"), (37, "Gece Mesaisi")],
        [(0, "SGK Sicil No: "), (4, "Mersis No: "), (16, "R"), (17, "Raporlu"), (21, "E"), (22, "Eksik Gün"), (26, "Y"),
            (27, "Yarım Gün"), (31, "S"), (32, "Yıllık İzin"), (36, "O"), (37, "Gündüz Mesaisi")],
        [(0, "Adres: "), (16, "K"), (17, "Yarım Gün Resmi Tatil"), (26, "C"), (27, "Yarım Gün Hafta Tatili")],
        [(0, "Merkez Adres: ")],
    ];

    /// <summary>Tutarı ya da miktarı kişinin yazacağı ek kazanç ve kesintiler: başlığı ve birimi.</summary>
    private static readonly (string Title, string Unit)[] Extras =
    [
        ("Fazla Mesai", "Saat"), ("Gece Mesaisi", "Saat"), ("Tatil Mesaisi", "Gün"), ("Yol", "Gün"), ("Yemek", "Gün"),
        .. new[]
        {
            "Aile", "Çocuk", "Evlenme", "Doğum", "Ölüm", "Askerlik", "Özel Sigorta", "Bireysel Emeklilik", "Prim", "İkramiye",
            "Kıdem Tazminatı", "İhbar Tazminatı", "Bayram", "Yakacak", "Huzur Hakkı", "Hayat Sigortası", "Avans", "icra", "Sendika",
            "Kesinti",
        }.Select(title => (title, "Net")),
    ];

    public static OutputSheet Build(TimesheetFileData data) => new("Sheet1",
    [
        [OutputCell.Header($"İşyeri:{data.CompanyName}{new string(' ', 36)}{MonthTitle(data.Month)} ayı Puantaj Listesi")],
        .. InformationLines.Select(InformationRow),
        TitleRow(),
        NumberRow(),
        UnitRow(data.Month),
        .. data.Rows.Select((row, index) => PersonRow(index + 1, row)),
    ])
    {
        ColumnWidths = [6, 23, 13, 11, 11, .. Enumerable.Repeat(4, DayColumns + 5), .. Enumerable.Repeat(12, Extras.Length + 2)],
        FrozenRows = 9,
    };

    /// <remarks>
    /// Zorunlu tek alan TC'dir: satırın hangi personele ait olduğu ondan anlaşılır. Ad ve giriş tarihi kartta da zorunludur.
    /// </remarks>
    public static FileRowCheck Check(TimesheetFileRow row)
    {
        var totals = row.Totals;
        (string Note, bool Applies)[] notes =
        [
            ($"{Hours(totals.ExtraHoursMinutes)} saat fazla süreli çalışma dosyada yer almaz, programda girin.", totals.ExtraHoursMinutes > 0),
            ("Hafta tatili ve resmî tatil çalışması tek sütunda toplandı; oranları farklıysa programda ayırın.",
                totals is { RestDayWorkDays: > 0, HolidayWorkDays: > 0 }),
            ("Tatil çalışmasının günlük süreyi aşan kısmı dosyada yer almaz, programda girin.", totals.RestWorkExcessMinutes > 0),
            ("Yemek günü yazılmamış, boş gider.", !totals.MealDaysEntered),
            ("Eksik gün nedeninin kodu yazılamadı, programda seçin.", MissingReasonCodes.IsUnknown(totals)),
            ("Kısmi süreli çalışanın prim günü hesaplanmaz; boş gider, programda girin.", totals.PremiumDays is null),
        ];
        return new FileRowCheck(
            row.Card.NationalId is null ? ["TC kimlik no"] : [], [.. notes.Where(n => n.Applies).Select(n => n.Note)]);
    }

    private static IReadOnlyList<OutputCell> InformationRow((int Column, string Text)[] line)
    {
        var cells = new OutputCell[line.Length == 0 ? 0 : line[^1].Column + 1];
        foreach (var (column, text) in line)
        {
            cells[column] = OutputCell.Of(text);
        }

        return cells;
    }

    private static IReadOnlyList<OutputCell> TitleRow() =>
        [.. Headers("Web Adresi: ", ""), .. Blanks(34), .. Headers("Toplam", "", "", "", "", "Eksik Gün Neden"),
            .. Extras.Select(extra => OutputCell.Header(extra.Title)), OutputCell.Header("İMZA")];

    private static IReadOnlyList<OutputCell> NumberRow() =>
        [.. Headers("SIRA", "", "T.C.", "GİRİŞ", "ÇIKIŞ"),
            .. Enumerable.Range(1, DayColumns).Select(day => OutputCell.Header($"{day}")),
            .. Headers("Çal", "Ssk", "İzin", "Gün", "Eks")];

    private static IReadOnlyList<OutputCell> UnitRow(TimesheetMonth month) =>
        [.. Headers("NO", " ADI SOYADI", "KİMLİK NO", "TARİHİ", "TARİHİ"),
            .. Enumerable.Range(0, DayColumns).Select(day =>
                OutputCell.Header(day < month.Length ? DayNames[(int)month.First.AddDays(day).DayOfWeek] : string.Empty)),
            .. Headers("Gün", "Gün", "Gün", "Top", "Gün", ""),
            .. Extras.Select(extra => OutputCell.Header(extra.Unit))];

    private static IReadOnlyList<OutputCell> PersonRow(int number, TimesheetFileRow row)
    {
        var codes = row.Days.Select(LucaWords.Of).Concat(Enumerable.Repeat("-", DayColumns - row.Days.Count)).ToList();
        var sums = DaySums.Of(codes);
        var totals = row.Totals;
        return
        [
            OutputCell.Of(number),
            OutputCell.Of($"{row.Card.FirstName} {row.Card.LastName}"),
            OutputCell.Of(row.Card.NationalId),
            OutputCell.Of(ShortDate(row.Card.HireDate)),
            OutputCell.Of(ShortDate(row.Card.TerminationDate)),
            .. codes.Select(code => OutputCell.Of(code)),
            OutputCell.Of(sums.Worked),
            OutputCell.Of(totals.PremiumDays),
            OutputCell.Of(sums.Leave),
            OutputCell.Of(sums.All),
            OutputCell.Of(sums.Missing),
            OutputCell.Of(MissingReasonCodes.Of(totals)),
            Quantity(totals.OvertimeMinutes / MinutesInHour),
            Quantity(null),
            Quantity(totals.RestDayWorkDays + totals.HolidayWorkDays - (totals.HolidayWorkHalfDays / 2m)),
            Quantity(null),
            Quantity(totals.MealDaysEntered ? totals.MealDays : null),
        ];
    }

    /// <summary>Şablon sıfırı da boş bırakır.</summary>
    private static OutputCell Quantity(decimal? value) => OutputCell.Of(value == 0m ? null : value);

    private static string Hours(int minutes) => (minutes / MinutesInHour).ToString("0.##", TurkishText.Culture);

    private static string MonthTitle(TimesheetMonth month) => $"{LucaWords.MonthName(month.Month).ToUpper(TurkishText.Culture)}/{month.Year}";

    /// <summary>Bu şablonda tarihler tarih değil metindir.</summary>
    private static string? ShortDate(DateOnly? date) => date?.ToString("dd'/'MM'/'yyyy", TurkishText.Culture);

    private static IEnumerable<OutputCell> Headers(params string[] titles) => titles.Select(OutputCell.Header);

    private static IEnumerable<OutputCell> Blanks(int count) => Enumerable.Repeat(OutputCell.Header(string.Empty), count);

    /// <summary>Gün harflerinin toplamları, şablonun kendi formülleriyle: yıllık izin (S) "İzin" sütununda sayılmaz.</summary>
    /// <remarks>Prim günü buradan bulunmaz, kapanan aydan gelir: şablonun formülü tam çalışılan şubatı 28 sayar.</remarks>
    private sealed record DaySums(decimal Worked, decimal Leave, decimal All, decimal Missing)
    {
        public static DaySums Of(IReadOnlyList<string> codes)
        {
            return new(Count("N") + (Count("K") / 2m), Count("İ"), codes.Count - Count("-"), Count("E") + Count("R"));

            decimal Count(string code) => codes.Count(c => c == code);
        }
    }
}
