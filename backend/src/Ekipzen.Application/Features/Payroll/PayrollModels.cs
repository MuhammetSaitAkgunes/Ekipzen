using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;

namespace Ekipzen.Application.Features.Payroll;

public enum PayrollState
{
    /// <summary>Ay kapanmamış ya da geri açılmış; bordro hesaplanmaz.</summary>
    MonthOpen,

    /// <summary>Hesap okunurken yapılır, müşavirin onayını bekler. Çalışan görmez.</summary>
    Draft,

    /// <summary>Müşavir onayladı, kayıt dondu. Çalışan kendi bordrosunu görür.</summary>
    Approved,
}

/// <summary>Bir ayın bordrosu.</summary>
/// <param name="State">Ayın durumu.</param>
/// <param name="UnsupportedMonth">Ay hiç kimse için hesaplanamıyorsa nedeni.</param>
/// <param name="Settings">O ay geçerli bordro ayarı; hiç yazılmamışsa boş.</param>
/// <param name="Fingerprint">
/// Hesabın, girdilerin ve karşılaştırmanın özeti. Onay isteğiyle geri gelir: onaylanan, ekranda görülen bordrodur. Onaylanacak
/// bir şey yoksa boş.
/// </param>
/// <param name="HasOpenItems">Hesaplanamayan, karşılaştırılmamış ya da farklı çıkan biri var; onay bekleyen ayda önceki ayların eski haline dayanan da sayılır.</param>
/// <param name="HasLostBasis">Birinin vergi matrahı ya da icra toplamı önceki ayların bugünkü haline uymuyor; kim olduğu uyarısında yazar.</param>
/// <param name="People">Ada göre sıralı. Ay kapalı değilse boş.</param>
/// <param name="History">Ayın bütün onayları, yeniden eskiye.</param>
public sealed record PayrollMonthDto(
    PayrollState State, string? UnsupportedMonth, PayrollSettingsDto? Settings, string? Fingerprint, bool HasOpenItems, bool HasLostBasis,
    IReadOnlyList<PayrollPersonDto> People, IReadOnlyList<PayrollApprovalDto> History)
{
    public override string ToString() => nameof(PayrollMonthDto);
}

/// <summary>Listedeki kişi. Ayda iki dönemi olanın iki satırı vardır.</summary>
/// <param name="GrossPay">Bu ve sonraki iki tutar, bordro hesaplanamadıysa boştur.</param>
/// <param name="Refusals">Neden hesaplanamadığı.</param>
/// <param name="Differences">Kabul edilen farkı aşan kalem sayısı.</param>
public sealed record PayrollPersonDto(
    int EmployeeId, string FirstName, string LastName, DateOnly HiredOn, decimal? GrossPay, decimal? NetPay, decimal? AmountPayable,
    IReadOnlyList<string> Refusals, IReadOnlyList<PayslipNotice> Notices, IReadOnlyList<PayrollWarning> Warnings,
    ComparisonState Comparison, int Differences)
{
    public override string ToString() => $"{nameof(PayrollPersonDto)} {EmployeeId}";
}

/// <param name="Id">Onayı geri alırken geri gönderilir.</param>
/// <param name="Withdrawal">Müşavir onayını geri aldıysa.</param>
/// <param name="IsInForce">Onay geçerli mi? Ay geri açıldıysa, geri alınmamış onay da geçersizdir.</param>
public sealed record PayrollApprovalDto(int Id, DateTime ApprovedAtUtc, string ApprovedBy, bool IsInForce, WithdrawalDto? Withdrawal);

public sealed record WithdrawalDto(DateTime AtUtc, string By, string Reason)
{
    public override string ToString() => nameof(WithdrawalDto);
}

/// <param name="Version">Düzeltirken ve silerken geri gönderilir.</param>
public sealed record PayrollSettingsDto(DateOnly EffectiveFrom, byte[] Version, MealPayment MealPayment, EmployerDiscount EmployerDiscount);

/// <summary>Bir kişinin ayı, kalem kalem.</summary>
/// <param name="State">Ayın durumu.</param>
/// <param name="Payslips">Kişinin o ay çalıştığı her dönem; ay kapalı değilse ya da kişi kapanışta yoksa boş.</param>
/// <param name="Entry">Ayın elle yazılan girdileri.</param>
/// <param name="External">Müşavirin programındaki tutarlar.</param>
/// <param name="Debts">Önce kesilen toplamı sorulabilecek icra dosyaları.</param>
public sealed record PayrollPersonDetailDto(
    int EmployeeId, string FirstName, string LastName, PayrollState State, IReadOnlyList<PayslipDto> Payslips, EntryDto Entry,
    ExternalStatementDto External, IReadOnlyList<GarnishmentDebtDto> Debts)
{
    public override string ToString() => $"{nameof(PayrollPersonDetailDto)} {EmployeeId}";
}

/// <param name="Version">Hiç yazılmamışsa boş.</param>
public sealed record EntryDto(byte[]? Version, MonthlyPayValues Values);

/// <param name="Version">Hiç yazılmamışsa boş.</param>
/// <param name="Amounts">Yalnız yazılan kalemler.</param>
public sealed record ExternalStatementDto(byte[]? Version, IReadOnlyList<ExternalAmount> Amounts);

public sealed record ExternalAmount(StatementLine Line, decimal Amount)
{
    public override string ToString() => nameof(ExternalAmount);
}

/// <param name="GarnishmentId">İcra kaydı.</param>
/// <param name="Office">İcra dairesi ya da kurum.</param>
/// <param name="FileNumber">Dosya no.</param>
public sealed record GarnishmentDebtDto(int GarnishmentId, string Office, string FileNumber)
{
    public override string ToString() => $"{nameof(GarnishmentDebtDto)} {GarnishmentId}";
}

/// <param name="Basis">Ücretin net mi brüt mü kararlaştırıldığı; hesaplanamadıysa boş.</param>
/// <param name="AppliesMinimumWageExemption">Asgari ücretin vergi istisnası bu işyerinde uygulandı mı; hesaplanamadıysa boş.</param>
/// <param name="Amounts">Hesaplanamadıysa boş.</param>
/// <param name="Garnishments">İcra dosyası başına kesinti.</param>
/// <param name="Comparison">Müşavirin programıyla kalem kalem; hesaplanamadıysa boş.</param>
public sealed record PayslipDto(
    DateOnly HiredOn, DateOnly? LeftOn, IReadOnlyList<string> Refusals, IReadOnlyList<PayslipNotice> Notices,
    IReadOnlyList<PayrollWarning> Warnings, WageBasis? Basis, TaxBaseSource? TaxBasesFrom, bool? AppliesMinimumWageExemption,
    PayslipAmountsDto? Amounts,
    IReadOnlyList<PayslipGarnishmentDto> Garnishments, IReadOnlyList<ComparisonLineDto> Comparison)
{
    public override string ToString() => nameof(PayslipDto);
}

public sealed record EarningDto(EarningKind Kind, decimal Amount)
{
    public override string ToString() => nameof(EarningDto);
}

/// <summary>Bordronun kalemleri. Alanların anlamı <see cref="PayrollStatement"/> içindedir.</summary>
public sealed record PayslipAmountsDto(
    int PremiumDays, int? WorkedDays, IReadOnlyList<EarningDto> Earnings, decimal GrossPay, decimal PremiumExemptMeal, decimal PremiumBase,
    decimal EmployeePremium, decimal EmployeeUnemployment, decimal TaxExemptMeal, decimal DisabilityDeduction, decimal TaxBase,
    decimal CumulativeTaxBase, decimal CalculatedIncomeTax, decimal IncomeTaxExemption, decimal IncomeTax, decimal StampTaxExemption,
    decimal StampTax, decimal NetPay, decimal GarnishmentTotal, decimal OtherDeductions, decimal AmountPayable, decimal EmployerPremium,
    decimal EmployerPremiumDiscount, decimal EmployerUnemployment, decimal EmployerCost)
{
    public override string ToString() => nameof(PayslipAmountsDto);
}

public sealed record PayslipGarnishmentDto(
    int GarnishmentId, DeductionType Type, GarnishmentLineState State, decimal CurrentAlimony, decimal TowardDebt, decimal PaidBefore)
{
    public override string ToString() => $"{nameof(PayslipGarnishmentDto)} {GarnishmentId}";
}

/// <param name="External">Yazılmamışsa boş.</param>
/// <param name="Differs">Fark, kabul edilen payı aşıyor.</param>
public sealed record ComparisonLineDto(StatementLine Line, decimal Calculated, decimal? External, bool Differs)
{
    public override string ToString() => nameof(ComparisonLineDto);
}
