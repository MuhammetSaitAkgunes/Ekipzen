using Ekipzen.Domain.Leave;

namespace Ekipzen.Domain.Timesheets;

/// <summary>Bazı nedenler sağlık ya da ceza bilgisidir; bu yüzden nedeni taşıyan kayıtlar metne çevrilince değer yazmaz.</summary>
/// <param name="Code">Yayınlanan kod değişmez; kayıtlarda bu durur.</param>
/// <param name="Name">SGK bildirimindeki adı.</param>
public sealed record MissingReason(string Code, string Name)
{
    public override string ToString() => nameof(MissingReason);
}

/// <summary>Ücret ödenmeyen günlerin nedenleri. Bir neden eklemek yalnız buraya bir satırdır.</summary>
/// <remarks>
/// Adlar: SGK'nın Sigortalı İşten Ayrılış Bildirgesi açıklamaları (sgk.gov.tr, okundu: 28.12.2026). İzinle ve raporla
/// gelen nedenler elle seçilmez, izin kaydından çıkar. Listede olmayanlar bu ürünün hesaplamadığı durumlardır: kısmi
/// istihdam, ev hizmeti, 5434 sayılı Kanun. "Birden fazla" da bir neden değildir, ayın nedenlerinden anlaşılır.
/// </remarks>
public static class MissingReasonCatalog
{
    private static readonly MissingReason Sick = new("sick", "İstirahat");
    private static readonly MissingReason UnpaidMaternity = new("unpaid_maternity", "Ücretsiz doğum izni");
    private static readonly MissingReason UnpaidTravel = new("unpaid_travel", "Ücretsiz yol izni");
    private static readonly MissingReason OtherUnpaidLeave = new("other_unpaid_leave", "Diğer ücretsiz izin");

    /// <summary>Eksik gün kaydında seçilebilenler, ekrandaki sırasıyla.</summary>
    public static IReadOnlyList<MissingReason> Enterable { get; } =
    [
        new("absent", "Devamsızlık"),
        new("discipline", "Disiplin cezası"),
        new("custody", "Gözaltına alınma"),
        new("detention", "Tutukluluk"),
        new("time_records", "Puantaj kayıtları"),
        new("short_time_work", "Kısa çalışma ödeneği"),
        new("strike", "Grev"),
        new("lockout", "Lokavt"),
        new("public_events", "Genel hayatı etkileyen olaylar"),
        new("natural_disaster", "Doğal afet"),
        new("termination_day", "Fesih tarihinde çalışmamış"),
        new("other", "Diğer"),
    ];

    private static readonly Dictionary<string, MissingReason> ByCode =
        Enterable.ToDictionary(r => r.Code, StringComparer.Ordinal);

    /// <summary>İzinden çıkan nedenler de içinde.</summary>
    private static readonly Dictionary<string, MissingReason> Every =
        Enterable.Concat([Sick, UnpaidMaternity, UnpaidTravel, OtherUnpaidLeave]).ToDictionary(r => r.Code, StringComparer.Ordinal);

    /// <summary>Hesaplanmış bir günün nedeni: elle seçilenler ve izinden çıkanlar.</summary>
    public static MissingReason? FindAny(string code) => Every.GetValueOrDefault(code);

    /// <returns>Yalnız elle seçilebilenler; ötekilerde <c>null</c>.</returns>
    public static MissingReason? Find(string? code) => code is null ? null : ByCode.GetValueOrDefault(code);

    /// <summary>İşverenin ödemediği iznin bildirilen nedeni; ödediği izinde <c>null</c>.</summary>
    public static MissingReason? Of(LeaveType leave) => leave switch
    {
        { Pay: LeavePay.Employer } => null,
        { Pay: LeavePay.SocialSecurity } => Sick,
        { Code: "maternity_unpaid" } => UnpaidMaternity,
        { Code: "travel" } => UnpaidTravel,
        _ => OtherUnpaidLeave,
    };
}
