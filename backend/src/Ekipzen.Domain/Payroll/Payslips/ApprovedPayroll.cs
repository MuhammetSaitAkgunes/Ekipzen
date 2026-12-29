using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Payroll.Payslips;

/// <summary>
/// Müşavirin bir ayın bordrosunu onaylaması. Bordro onay anında yeniden hesaplanır ve <see cref="ApprovedPayslip"/>
/// satırlarında donar. Ayın kapanışına bağlıdır: ay geri açılınca ya da müşavir onayını geri alınca geçersizdir, satırlar
/// geçmiş olarak kalır.
/// </summary>
/// <remarks>Resmî bordro değildir; o, müşavirin programında kalır.</remarks>
public sealed class ApprovedPayroll : ITenantScoped
{
    private readonly List<ApprovedPayslip> _payslips = [];

    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public required int MonthClosingId { get; init; }

    public MonthClosing? Closing { get; private set; }

    /// <summary>Ayın ilk günü.</summary>
    public required DateOnly Month { get; init; }

    /// <summary>Onay isteğinin kendi numarası; aynı gönderim ikinci bir onay yazmaz.</summary>
    public required Guid CreationRequestId { get; init; }

    public required DateTime ApprovedAtUtc { get; init; }

    public required string ApprovedByUserId { get; init; }

    /// <summary>O andaki adı: hesap platform veritabanındadır ve sonradan değişebilir.</summary>
    public required string ApprovedByName { get; init; }

    public DateTime? WithdrawnAtUtc { get; private set; }

    public string? WithdrawnByUserId { get; private set; }

    public string? WithdrawnByName { get; private set; }

    /// <summary>Kişi adı ya da ücret geçebilir, açık durmaz.</summary>
    public string? WithdrawReasonProtected { get; private set; }

    public IReadOnlyList<ApprovedPayslip> Payslips => _payslips;

    public void Freeze(Payslip payslip, string recordProtected) => _payslips.Add(new ApprovedPayslip
    {
        EmployeeId = payslip.EmployeeId,
        HiredOn = payslip.HiredOn,
        IsCalculated = payslip.Statement is not null,
        RecordProtected = recordProtected,
    });

    public void Withdraw(DateTime nowUtc, string userId, string name, string reasonProtected)
    {
        if (WithdrawnAtUtc is not null)
        {
            throw new InvalidOperationException("Bu onay zaten geri alınmış.");
        }

        (WithdrawnAtUtc, WithdrawnByUserId, WithdrawnByName, WithdrawReasonProtected) = (nowUtc, userId, name, reasonProtected);
    }
}

/// <summary>Onaylı bordroda bir kişinin bir dönemi. Satır yazıldıktan sonra değişmez.</summary>
public sealed class ApprovedPayslip : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public int ApprovedPayrollId { get; private set; }

    public ApprovedPayroll? Payroll { get; private set; }

    public required int EmployeeId { get; init; }

    public required DateOnly HiredOn { get; init; }

    /// <summary>Hesaplanamayan kişi de kayıttadır, ama çalışana gösterilecek bir bordrosu yoktur.</summary>
    public required bool IsCalculated { get; init; }

    /// <summary><see cref="Payslip"/>, bütünüyle şifreli: ücret, engellilik, teşvik ve icra taşır.</summary>
    public required string RecordProtected { get; init; }
}
