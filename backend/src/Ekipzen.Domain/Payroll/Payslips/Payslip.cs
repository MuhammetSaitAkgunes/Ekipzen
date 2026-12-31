namespace Ekipzen.Domain.Payroll.Payslips;

/// <summary>Yıl içinde birikmiş vergi matrahının nereden geldiği.</summary>
public enum TaxBaseSource
{
    /// <summary>Yılın ilk ayı; matrah sıfırdan başlar.</summary>
    YearStart,

    /// <summary>Kişi bu ay işe girdi, önceki işverenin matrahı yazılmadı; sıfırdan başlatıldı.</summary>
    StartedHere,

    /// <summary>Çalışılan önceki ayın Ekipzen'deki onaylı bordrosu.</summary>
    EarlierPayroll,

    /// <summary>Elle yazıldı.</summary>
    Entered,

    /// <summary>Müşavirin programının dökümünden doldu; istisna matrahını Ekipzen buldu (<see cref="EarlierTaxBases"/>).</summary>
    ExternalStatement,
}

/// <summary>Bordro hesaplandı, ama biri bilmeli.</summary>
public enum PayslipNotice
{
    /// <summary>Matrah sıfırdan başlatıldı; kişi yıl içinde başka yerde çalıştıysa onun matrahı yazılmalı.</summary>
    EarlierEmployerNotEntered,

    /// <summary>Matrah önceki ayın bordrosundan geldi, elle yazılan kullanılmadı.</summary>
    EnteredTaxBasesNotUsed,

    /// <summary>Bugün kapalı bir icra dosyası o ay açıktı; kapanan dosya hesaba girmez.</summary>
    GarnishmentClosedSince,

    /// <summary>Önceki iki aya yazılmış ek ödemenin prim tavanını aşıp aşmadığı bilinmiyor; aşan kısım bu ayın primine girerdi.</summary>
    PremiumCarryUnknown,

    /// <summary>Kullanılan vergi matrahı ya da icraya önce kesilen toplam, önceki ayların bugünkü haline uymuyor.</summary>
    BasesOutdated,
}

/// <summary>
/// Bir personelin bir çalışma döneminin bir aylık bordrosu: kullanılan bütün girdiler, sonuç ya da neden hesaplanamadığı ve
/// müşavirin programındaki tutarlar.
/// </summary>
/// <remarks>
/// Müşavir onaylayınca olduğu gibi donar. Biçimi veritabanında kalıcıdır (<c>DonmusBordronunBicimi_Degismez</c> testi): bu
/// kaydın ve taşıdığı kayıtların alanı silinmez, adı değişmez, yeni alan boş olabilir.
/// </remarks>
public sealed record Payslip
{
    public required int EmployeeId { get; init; }

    /// <summary>Ayın ilk günü.</summary>
    public required DateOnly Month { get; init; }

    /// <summary>Dönemin işe giriş günü; aynı ayda iki dönemi olanın bordroları bununla ayrılır.</summary>
    public required DateOnly HiredOn { get; init; }

    /// <summary>Son çalışma günü, yalnız bu ayın içindeyse.</summary>
    public required DateOnly? LeftOn { get; init; }

    /// <summary>Hesaba giren değerler. Biri eksikse boştur, nedeni <see cref="Refusals"/> içindedir.</summary>
    public required PayrollInput? Input { get; init; }

    /// <summary>Hesaplanamadıysa boş.</summary>
    public required PayrollStatement? Statement { get; init; }

    public required IReadOnlyList<PayrollRefusal> Refusals { get; init; }

    public required IReadOnlyList<PayslipNotice> Notices { get; init; }

    /// <summary>Matrah bulunamadıysa boş.</summary>
    public required TaxBaseSource? TaxBasesFrom { get; init; }

    /// <summary>Matrahın alındığı onaylı bordro. O bordro sonradan geçersiz olursa bu bordronun dayanağı da kalmaz.</summary>
    public required int? TaxBasesPayrollId { get; init; }

    /// <summary>Müşavirin programındaki bordronun yazılan kalemleri.</summary>
    public required IReadOnlyDictionary<StatementLine, decimal> External { get; init; }

    public bool HasOutdatedBases => Notices.Contains(PayslipNotice.BasesOutdated);

    public ComparisonState Comparison => this switch
    {
        { Statement: null } => ComparisonState.NotCalculated,
        { External.Count: 0 } => ComparisonState.NotEntered,
        _ => Compare().Any(line => line.Differs) ? ComparisonState.Differs : ComparisonState.Matches,
    };

    /// <summary>Bütün kalemler, ekrandaki sırayla. Hesaplanamayan bordroda boştur.</summary>
    public IReadOnlyList<LineComparison> Compare() => Statement is { } statement
        ? [.. Enum.GetValues<StatementLine>().Select(line =>
            new LineComparison(line, statement.AmountOf(line), External.TryGetValue(line, out var amount) ? amount : null))]
        : [];

    /// <summary>Aynı bordro; önceki aylara bakan uyarılar donduğu günkü değil, bugünkü haliyle.</summary>
    public Payslip WithNoticesOf(PayrollHistory today) => this with
    {
        Notices =
        [
            .. Notices.Where(n => n is not (PayslipNotice.BasesOutdated or PayslipNotice.PremiumCarryUnknown)),
            .. Statement is not null && (today.MayCarryPremium(Month) || today.CarriesPremium(Month))
                ? [PayslipNotice.PremiumCarryUnknown] : Array.Empty<PayslipNotice>(),
            .. today.HasOutdatedBases(this) ? [PayslipNotice.BasesOutdated] : Array.Empty<PayslipNotice>(),
        ],
    };

    /// <summary>Record'un kendi metni bütün alanları yazar; ücret ve icra günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(Payslip);
}
