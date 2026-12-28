using Ekipzen.Domain.Payroll.WorkPay;

namespace Ekipzen.Domain.Payroll;

/// <summary>Çalışanın sigorta ve vergi durumu. Yalnız <see cref="Standard"/> hesaplanır, ötekiler reddedilir.</summary>
public enum WorkerProfile
{
    /// <summary>Kimse seçmemiş. Standart sayılmaz.</summary>
    Unspecified,

    /// <summary>Yurt içinde, özel sektörde, 5510 sayılı Kanunun 4/a bendine tabi, teşviksiz çalışan.</summary>
    Standard,

    /// <summary>Emekli olup sosyal güvenlik destek primiyle çalışan.</summary>
    Retired,

    ApprenticeOrIntern,
    PublicSector,
    DomesticWorker,
    Seafarer,

    /// <summary>Yurt dışında çalışan, dar mükellef ya da başka ülkenin sigortasına bağlı kişi.</summary>
    ForeignScheme,

    /// <summary>Ar-Ge, teknoloji geliştirme bölgesi, serbest bölge gibi vergi ya da prim teşviki.</summary>
    Incentive,

    /// <summary>Sendika aidatı ya da şahıs sigortası gibi vergi matrahını azaltan başka bir indirimi olan.</summary>
    OtherTaxDeduction,

    /// <summary>
    /// Önceki iki ayda prim tavanını aşan ek ödemesi olan. Aşan kısım bu ayın prim matrahına eklenir (5510, m. 80).
    /// </summary>
    CarriedPremiumBase,
}

public enum WageBasis
{
    Gross,

    /// <summary>
    /// Ücret net kararlaştırılmış; bordrodaki bütün ödemeler net tutar sayılır ve brütleri bulunur.
    /// </summary>
    Net,
}

public enum DisabilityDegree
{
    None,
    First,
    Second,
    Third,
}

/// <summary>İşveren payındaki genel indirim. Şartları (borçsuzluk, süresinde bildirim) burada denetlenmez.</summary>
public enum EmployerDiscount
{
    None,
    General,
    Manufacturing,
}

/// <summary>
/// Yemek yardımının ödenme biçimi. İstisna sınırı aynıdır; sınırı aşan kısım nakitte brüt ücrete eklenir, kartta ise
/// net ödenmiş ücret sayılır (Gelir Vergisi Genel Tebliği 322 ve 186).
/// </summary>
public enum MealPayment
{
    /// <summary>Kimse seçmemiş. Yemek yardımı varsa bordro reddedilir.</summary>
    Unspecified,

    Cash,

    /// <summary>Yemek kartı, yemek çeki ya da yemek veren işletmeye ödeme.</summary>
    Card,
}

/// <summary>Bir personelin bir aylık bordrosunun girdisi. Tutarlar lira, en çok iki ondalıklıdır.</summary>
public sealed record PayrollInput
{
    /// <summary>Ayın ilk günü.</summary>
    public required DateOnly Month { get; init; }

    public required WorkerProfile Profile { get; init; }

    /// <summary>Tam ayın ücreti; eksik gün burada düşülmez.</summary>
    public required decimal MonthlyWage { get; init; }

    public required WageBasis Basis { get; init; }

    /// <summary>Prim ödenen gün, ay kaç çekerse çeksin en çok 30. Ücret de bu güne göre oranlanır.</summary>
    public required int PremiumDays { get; init; }

    /// <summary>
    /// Firmanın ve kişinin hesap değerleri. Boşsa kanundakiler uygulanır. Puantajın hesabı da aynı değerleri ve aynı formülü
    /// kullanır (<see cref="PayRates.AmountOf"/>).
    /// </summary>
    public PayRates? Rates { get; init; }

    /// <summary>Haftalık 45 saati aşan çalışma.</summary>
    public decimal OvertimeHours { get; init; }

    /// <summary>Haftası 45 saatten kısa olanın 45 saate kadarki fazla süreli çalışması.</summary>
    public decimal ExtraHours { get; init; }

    public decimal RestDayWorkDays { get; init; }

    /// <summary>Resmî tatilde çalışılan gün; arife yarım gündür.</summary>
    public decimal HolidayWorkDays { get; init; }

    public decimal Bonus { get; init; }

    /// <summary>Nakit yol parası; bütünüyle vergi ve prime tabidir.</summary>
    public decimal TransportAllowance { get; init; }

    /// <summary>Bütünüyle vergi ve prime tabi öteki ödemeler.</summary>
    public decimal OtherEarnings { get; init; }

    /// <summary>
    /// İşyerinde yemek verilmeyen günler için ödenen ayın toplamı. Kartta katma değer vergisi hariç tutar yazılır: vergi
    /// istisnasının günlük sınırına KDV dahil değildir (Gelir Vergisi Genel Tebliği 186, bölüm 3).
    /// </summary>
    public decimal MealAllowance { get; init; }

    public MealPayment MealPayment { get; init; }

    /// <summary>Yemek yardımı ödenen gün.</summary>
    public int MealDays { get; init; }

    /// <summary>
    /// Puantajdaki fiilî çalışma günü; ücreti değiştirmez. Yemek istisnası yalnız çalışılan güne tanındığı için yemek
    /// günüyle karşılaştırılır.
    /// </summary>
    public int? WorkedDays { get; init; }

    public required DisabilityDegree Disability { get; init; }

    public required EmployerDiscount EmployerDiscount { get; init; }

    /// <summary>
    /// Asgari ücretin gelir ve damga vergisi istisnası bu işverende mi uygulanıyor. Birden çok işvereni olanda yalnız
    /// en yüksek ücreti ödeyen uygular; ay içinde işveren değiştirende o ayı eski işveren kullanmış olabilir.
    /// </summary>
    public required bool AppliesMinimumWageExemption { get; init; }

    /// <summary>Yılbaşından bu aya kadar biriken gelir vergisi matrahı, devredilen önceki işveren matrahıyla birlikte.</summary>
    public required decimal TaxBaseBefore { get; init; }

    /// <summary>
    /// Aynı yılda istisnanın bu işverende uygulandığı önceki ayların asgari ücret matrahı toplamı: önceki ayın
    /// <see cref="PayrollStatement.CumulativeMinimumWageTaxBase"/> değeri. Yıl içinde işe girende sıfırdan başlar
    /// (Gelir Vergisi Genel Tebliği 319, Örnek 7 ve 15).
    /// </summary>
    public required decimal MinimumWageTaxBaseBefore { get; init; }

    public IReadOnlyList<GarnishmentClaim> Garnishments { get; init; } = [];

    /// <summary>Avans gibi, icradan sonra kalan netten düşülen kesintiler.</summary>
    public decimal OtherDeductions { get; init; }

    /// <summary>Record'un kendi metni bütün alanları yazar; ücret bilgisi günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(PayrollInput);
}
