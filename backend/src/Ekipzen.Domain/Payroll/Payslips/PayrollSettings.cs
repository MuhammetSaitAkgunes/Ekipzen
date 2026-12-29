using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Payroll.Payslips;

/// <summary>
/// Firmanın bütün bordrolarına uygulanan iki seçim ve geçerli olduğu ilk ay. Kapanmış ayın parçası değildir: puantajı
/// değiştirmez, yalnız onaylanmamış bordronun hesabına girer. Onaylanan bordro kullandığını kendi kaydında taşır.
/// </summary>
public sealed class PayrollSettings : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>Ayın ilk günü.</summary>
    public required DateOnly EffectiveFrom { get; init; }

    public required MealPayment MealPayment { get; set; }

    /// <summary>Teşvik numarası 05510 olan çalışanlara uygulanır; oranı işyerinin iş kolundan bulunur.</summary>
    public required EmployerDiscount EmployerDiscount { get; set; }

    public required DateTime UpdatedAtUtc { get; set; }

    public required string UpdatedByUserId { get; set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki kişinin düzeltmesi birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];
}
