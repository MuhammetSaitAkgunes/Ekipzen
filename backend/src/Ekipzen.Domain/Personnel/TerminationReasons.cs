using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Personnel;

/// <summary>
/// SGK işten ayrılış bildirgesindeki ayrılış nedenleri. Neden hastalığı ya da malullüğü ele verebildiği için sağlık
/// bilgisi gibi korunur.
/// </summary>
/// <remarks>
/// 28.12.2026'da okundu. Yürürlükteki liste: https://uyg.sgk.gov.tr/SigortaliTescil/jsp/nedenleryeni.html. Orada artık
/// bulunmayan 29, 35, 36 ve 41, bildirgenin SGK sayfasındaki açıklamasından: eski ayrılışlar o kodlarla bildirildi.
/// </remarks>
public static class TerminationReasons
{
    public const int CodeLength = 2;

    private const string NoLongerListed = " (yeni bildirimde kullanılmaz)";

    public static IReadOnlyList<NamedCode> All { get; } =
    [
        new("01", "Deneme süreli iş sözleşmesinin işverence feshi"),
        new("02", "Deneme süreli iş sözleşmesinin işçi tarafından feshi"),
        new("03", "Belirsiz süreli iş sözleşmesinin işçi tarafından feshi (istifa)"),
        new("04", "Belirsiz süreli iş sözleşmesinin işveren tarafından haklı sebep bildirilmeden feshi"),
        new("05", "Belirli süreli iş sözleşmesinin sona ermesi"),
        new("08", "Emeklilik (yaşlılık) veya toptan ödeme"),
        new("09", "Malulen emeklilik"),
        new("10", "Ölüm"),
        new("11", "İş kazası sonucu ölüm"),
        new("12", "Askerlik"),
        new("13", "Kadın işçinin evlenmesi"),
        new("14", "Emeklilik için yaş dışında diğer şartların tamamlanması"),
        new("15", "Toplu işçi çıkarma"),
        new("16", "Sözleşme sona ermeden aynı işverenin diğer işyerine nakil"),
        new("17", "İşyerinin kapanması"),
        new("18", "İşin sona ermesi"),
        new("19", "Mevsim bitimi (sözleşme askıda; yeniden başlatılmayacaksa 04)"),
        new("20", "Kampanya bitimi (sözleşme askıda; yeniden başlatılmayacaksa 04)"),
        new("21", "Statü değişikliği"),
        new("22", "Diğer nedenler"),
        new("23", "İşçi tarafından zorunlu nedenle fesih"),
        new("24", "İşçi tarafından sağlık nedeniyle fesih"),
        new("25", "İşçi tarafından işverenin ahlak ve iyi niyet kurallarına aykırı davranışı nedeniyle fesih"),
        new("26", "Disiplin kurulu kararı ile fesih"),
        new("27", "İşveren tarafından zorunlu nedenlerle ve tutukluluk nedeniyle fesih"),
        new("28", "İşveren tarafından sağlık nedeni ile fesih"),
        new("29", "İşveren tarafından işçinin ahlak ve iyi niyet kurallarına aykırı davranışı nedeniyle fesih" + NoLongerListed),
        new("30", "Vize süresinin bitimi (sözleşme askıda; yeniden başlatılmayacaksa 04)"),
        new("31", "Borçlar, Sendikalar, Grev ve Lokavt kanunları kapsamında kendi istek ve kusuru dışında fesih"),
        new("32", "4046 sayılı Kanun md. 21'e göre özelleştirme nedeni ile fesih"),
        new("33", "Gazeteci tarafından sözleşmenin feshi"),
        new("34", "İşyerinin devri, işin veya işyerinin niteliğinin değişmesi nedeniyle fesih"),
        new("35", "6495 sayılı Kanun kapsamında devlet memurluğuna geçiş" + NoLongerListed),
        new("36", "KHK ile işyerinin kapatılması" + NoLongerListed),
        new("37", "KHK ile kamu görevinden çıkarma"),
        new("38", "Doğum nedeniyle işten ayrılma"),
        new("39", "696 sayılı KHK ile kamu işçiliğine geçiş"),
        new("40", "696 sayılı KHK ile kamu işçiliğine geçilememesi sebebiyle çıkış"),
        new("41", "Resen işten ayrılış bildirgesi düzenlenenler" + NoLongerListed),
        MoralGround("42", "a", "işe girerken işvereni yanıltma"),
        MoralGround("43", "b", "işverenin şeref ve namusuna dokunma, asılsız ihbar"),
        MoralGround("44", "c", "başka bir işçiye cinsel taciz"),
        MoralGround("45", "d", "sataşma, işyerinde alkol ya da uyuşturucu"),
        MoralGround("46", "e", "güveni kötüye kullanma, hırsızlık, sır açıklama"),
        MoralGround("47", "f", "işyerinde yedi günden fazla hapisle cezalandırılan suç"),
        MoralGround("48", "g", "izinsiz ya da haklı neden olmadan devamsızlık"),
        MoralGround("49", "h", "hatırlatıldığı halde görevi yapmama"),
        MoralGround("50", "ı", "iş güvenliğini tehlikeye düşürme, işyerine zarar verme"),
    ];

    private static readonly HashSet<string> Codes = [.. All.Select(reason => reason.Code)];

    public static bool Contains(string code) => Codes.Contains(code);

    /// <summary>SGK listesi bu kodlarda yalnız bendi yazar; açıklama kanundaki bendin özetidir.</summary>
    private static NamedCode MoralGround(string code, string clause, string summary) =>
        new(code, $"İşveren feshi, 4857 md. 25/II-{clause}: {summary}");
}
