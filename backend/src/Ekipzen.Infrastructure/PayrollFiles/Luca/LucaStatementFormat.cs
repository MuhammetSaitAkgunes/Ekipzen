using Ekipzen.Application.Features.Payroll;
using Ekipzen.Domain.Payroll.Payslips;

namespace Ekipzen.Infrastructure.PayrollFiles.Luca;

/// <summary>Luca'nın Excel'e aktardığı aylık bordro dökümü ("... AYI MAAŞ BORDROSU").</summary>
/// <remarks>
/// Sütunların anlamı 31.12.2026'da bir aylık dökümün tutarlarından ayrı bir hesapla bulundu, en çok bir kuruş farkla tuttu.
/// Dökümde olmayanlar: işsizlik işçi payı ve asgari ücretin iki istisnası. Sondaki kazanç sütunları aydan aya değişir, okunmaz.
/// </remarks>
public sealed class LucaStatementFormat : IExternalStatementFormat
{
    public IReadOnlyList<string> Signature { get; } = ["TCKN", "SSK M.", "G.V.M"];

    public IReadOnlyList<(StatementLine Line, string Header)> Lines { get; } =
    [
        // Yemek içindedir; "Nor.Kazanç" yemeksiz ve ek ödemesizdir.
        (StatementLine.GrossPay, "Top.Kazanç"),
        (StatementLine.PremiumBase, "SSK M."),
        (StatementLine.EmployeePremium, "SSK İşçi"),

        // Sigorta payı ile işsizlik payı tek sütundadır.
        (StatementLine.EmployerPremiumAndUnemployment, "SSK İşveren"),
        (StatementLine.TaxBase, "G.V.M"),
        (StatementLine.CumulativeTaxBase, "Top.GVM"),

        // İstisna düşüldükten sonra kesilen vergi.
        (StatementLine.IncomeTax, "Kalan GV"),
        (StatementLine.StampTax, "Damga V"),
        (StatementLine.NetPay, "Net Kazanç"),
        (StatementLine.AmountPayable, "N.Ödenen"),
    ];

    public IReadOnlyList<(string Header, string Remark)> Remarks { get; } =
    [
        ("Öz.Kesinti", "Özel kesintisi var. Dosya avansı icradan ayırmadığı için bu sütun karşılaştırılmadı; tutmuyorsa net ödenende fark çıkar."),
    ];
}
