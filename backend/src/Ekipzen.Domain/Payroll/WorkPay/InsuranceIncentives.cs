using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Payroll.WorkPay;

/// <summary>
/// Sigorta primi teşvikleri ve prim beyannamesine yazılan kanun numaraları. Numara engelliliği ya da sosyal yardımı ele
/// verebildiği için sağlık bilgisi gibi korunur.
/// </summary>
/// <remarks>
/// Kaynak, 28.12.2026'da okundu: SGK Sigorta Primleri Genel Müdürlüğü, "Sigorta Primi Teşvikleri 2026", "Belge kanun no"
/// alanı (sgk.gov.tr). Numaralar beş haneye sıfırla tamamlandı. 5510 indiriminin oranı işyerinin iş kolundan bulunur, iki
/// ve beş puanda numara aynıdır (SGK Genelgesi 2026/1).
/// </remarks>
public static class InsuranceIncentives
{
    /// <summary>Teşvik uygulanmıyor. SGK listesinde yoktur, Ekipzen'in işaretidir: "yazılmamış" ile karışmaz.</summary>
    public const string None = "00000";

    /// <summary>İşveren payındaki genel indirim; oranı kişiden değil işyerinin iş kolundan bulunur.</summary>
    public const string EmployerDiscount = "05510";

    public static IReadOnlyList<NamedCode> All { get; } =
    [
        new(None, "Teşvik yok"),
        new(EmployerDiscount, "İşveren payında puan indirimi (5510 md. 81/1-ı)"),
        new("06111", "Genç, kadın ve mesleki belge sahibi istihdamı (4447 geçici md. 10)"),
        new("14857", "Engelli sigortalı istihdamı (4857 md. 30)"),
        new("15921", "İşsizlik ödeneği alanların istihdamı (4447 md. 50)"),
        new("05746", "Araştırma, geliştirme ve tasarım (5746 md. 3)"),
        new("15746", "Araştırma, geliştirme ve tasarım (5746 md. 3)"),
        new("02828", "Sosyal hizmetlerden yararlananların istihdamı (2828 ek md. 1)"),
        new("03294", "Sosyal yardım alanların istihdamı (3294 ek md. 5)"),
        new("06486", "Yurt dışına götürülen sigortalılar (5510 md. 81/1-i)"),
        new("16322", "Yatırımlarda devlet yardımı (5510 ek md. 2)"),
        new("26322", "Yatırımlarda devlet yardımı (5510 ek md. 2)"),
        new("25510", "Yatırımlarda devlet yardımı (5510 ek md. 2)"),
        new("09903", "Yatırımlarda devlet yardımı (5510 ek md. 2)"),
        new("19903", "Yatırımlarda devlet yardımı (5510 ek md. 2)"),
        new("29903", "Yatırımlarda devlet yardımı (5510 ek md. 2)"),
        new("39903", "Yatırımlarda devlet yardımı (5510 ek md. 2)"),
        new("25225", "Kültür yatırımları ve girişimleri (5225 md. 5)"),
        new("55225", "Kültür yatırımları ve girişimleri (5225 md. 5)"),
    ];

    private static readonly HashSet<string> Codes = [.. All.Select(incentive => incentive.Code)];

    public static bool Contains(string code) => Codes.Contains(code);
}
