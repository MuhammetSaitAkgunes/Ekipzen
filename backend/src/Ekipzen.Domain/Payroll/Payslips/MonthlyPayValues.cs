namespace Ekipzen.Domain.Payroll.Payslips;

/// <summary>
/// Kişinin bir ayına özel, puantajdan ve karttan çıkmayan bordro girdileri. Yazılmayan tutar sıfırdır; yazılmayan matrah
/// ve icra toplamı ise "bilinmiyor" demektir.
/// </summary>
public sealed record MonthlyPayValues
{
    public static readonly MonthlyPayValues Empty = new();

    public decimal Bonus { get; init; }

    /// <summary>Nakit yol parası.</summary>
    public decimal TransportAllowance { get; init; }

    /// <summary>Bütünüyle vergi ve prime tabi öteki ödemeler.</summary>
    public decimal OtherEarnings { get; init; }

    /// <summary>Avans gibi, netten düşülen kesintiler.</summary>
    public decimal OtherDeductions { get; init; }

    /// <summary>Bu aydan önce, yıl içinde birikmiş gelir vergisi matrahı. Önceki ayın bordrosu Ekipzen'de yoksa yazılır.</summary>
    public decimal? TaxBaseBefore { get; init; }

    /// <summary>Aynı şekilde, asgari ücret istisnasının birikmiş matrahı. İkisi birlikte yazılır.</summary>
    public decimal? MinimumWageTaxBaseBefore { get; init; }

    /// <summary>
    /// İki matrahı dökümün aktarımı yazdı, kişi değil. Yalnız böyle olanı yeni bir döküm değiştirebilir.
    /// </summary>
    public bool TaxBasesFromStatement { get; init; }

    /// <summary>Bu aydan önce icra dosyalarının borcuna sayılmış kesintiler.</summary>
    public IReadOnlyList<PaidDebt> PaidDebts { get; init; } = [];

    public bool HasExtraPayment => Bonus + TransportAllowance + OtherEarnings > 0m;

    public bool HasTaxBases => TaxBaseBefore is not null && MinimumWageTaxBaseBefore is not null;

    /// <summary>
    /// Kişinin kaydettiği girdiler. Matrahların nereden geldiğini istek belirleyemez: dökümden dolan ancak kişi ona dokunmadıysa
    /// öyle kalır.
    /// </summary>
    /// <param name="earlier">Yerini aldığı kayıt.</param>
    public MonthlyPayValues EnteredOver(MonthlyPayValues earlier) => this with
    {
        TaxBasesFromStatement = earlier.TaxBasesFromStatement
            && (TaxBaseBefore, MinimumWageTaxBaseBefore) == (earlier.TaxBaseBefore, earlier.MinimumWageTaxBaseBefore),
    };

    public bool SameAs(MonthlyPayValues other) =>
        this with { PaidDebts = [] } == other with { PaidDebts = [] } && PaidDebts.ToHashSet().SetEquals(other.PaidDebts);

    /// <summary>Record'un kendi metni bütün alanları yazar; ücret bilgisi günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(MonthlyPayValues);
}

/// <param name="GarnishmentId">İcra kaydı.</param>
/// <param name="Amount">Borca sayılan toplam; hiç kesilmediyse sıfır.</param>
public sealed record PaidDebt(int GarnishmentId, decimal Amount)
{
    public override string ToString() => $"{nameof(PaidDebt)} {GarnishmentId}";
}
