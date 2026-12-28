namespace Ekipzen.Domain.Leave;

/// <summary>
/// İzin türleri, ekrandaki sırasıyla. Tür eklemek ya da değişen bir süreyi yazmak yalnız buraya bir satırdır.
/// </summary>
/// <remarks>
/// Kaynak: 4857 sayılı İş Kanunu md. 56, 74 ve ek md. 2 (mevzuat.gov.tr, 7578 sayılı Kanun işlenmiş hali,
/// okundu: 28.12.2026). Süreler yalnız uyarır, engellemez: sözleşme fazlasını verebilir, çoğul gebelikte iki
/// hafta eklenir.
/// </remarks>
public static class LeaveCatalog
{
    public const string AnnualCode = "annual";

    /// <summary>4857'nin yürürlüğe girdiği gün; ek md. 2 daha sonra geldi ama daha eski izin kaydı girilmez.</summary>
    private static readonly DateOnly LabourLaw = new(2003, 6, 10);

    /// <summary>Analık ve babalık sürelerini uzatan 7578 sayılı Kanun'un yürürlüğü.</summary>
    private static readonly DateOnly LongerParentalLeave = new(2026, 5, 1);

    public static IReadOnlyList<LeaveType> Types { get; } =
    [
        new(AnnualCode, "Yıllık ücretli izin", LeavePay.Employer, IsAnnual: true),
        new("sick", "İstirahat raporu", LeavePay.SocialSecurity),
        new("marriage", "Evlenme izni", LeavePay.Employer, Limits: [new(LabourLaw, 3)]),
        new("bereavement", "Ölüm izni", LeavePay.Employer, Limits: [new(LabourLaw, 3)]),
        new("paternity", "Eşin doğum yapması", LeavePay.Employer, Limits: [new(LabourLaw, 5), new(LongerParentalLeave, 10)]),
        new("maternity", "Analık izni", LeavePay.SocialSecurity, Limits: [new(LabourLaw, 16 * 7), new(LongerParentalLeave, 24 * 7)]),
        new("maternity_unpaid", "Analık sonrası ücretsiz izin", LeavePay.Unpaid, Limits: [new(LabourLaw, 184)]),
        new("adoption", "Evlat edinme izni (3 gün)", LeavePay.Employer, Limits: [new(LabourLaw, 3)]),
        new("adoption_long", "Üç yaşından küçük çocuğu evlat edinme (8 hafta)", LeavePay.SocialSecurity, Limits: [new(LabourLaw, 8 * 7)]),
        new("foster_care", "Koruyucu aile izni", LeavePay.Unpaid, Limits: [new(LongerParentalLeave, 10)]),
        new("child_treatment", "Engelli ya da süreğen hasta çocuğun tedavisi", LeavePay.Employer, Limits: [new(LabourLaw, 10)]),
        new("travel", "Yıllık izin yol izni", LeavePay.Unpaid, Limits: [new(LabourLaw, 4)]),
        new("unpaid", "Ücretsiz izin", LeavePay.Unpaid),
        new("other_paid", "Diğer ücretli izin", LeavePay.Employer),
    ];

    private static readonly Dictionary<string, LeaveType> ByCode =
        Types.ToDictionary(t => t.Code, StringComparer.Ordinal);

    public static LeaveType? Find(string? code) => code is null ? null : ByCode.GetValueOrDefault(code);
}
