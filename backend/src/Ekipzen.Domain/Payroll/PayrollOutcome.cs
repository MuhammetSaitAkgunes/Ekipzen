using System.Diagnostics.CodeAnalysis;

namespace Ekipzen.Domain.Payroll;

public enum RefusalReason
{
    /// <summary>Ayın kanuni tutarları yok ya da kesinleşmemiş.</summary>
    MonthNotConfirmed,

    /// <summary>Çalışanın durumu ya da ödemesi hesabın kapsamı dışında.</summary>
    NotSupported,

    /// <summary>Girdi eksik ya da çelişkili.</summary>
    InvalidInput,

    /// <summary>Ek ödeme prim tavanını aşıyor; aşan kısım sonraki iki ayın primine devrettiği için o aylar da hesaplanamaz.</summary>
    PremiumCeilingExceeded,
}

/// <param name="Message">Ekranda gösterilebilir; tutar içermez.</param>
public sealed record PayrollRefusal(RefusalReason Reason, string Message);

/// <summary>Ya bordro ya da neden hesaplanmadığı. Emin olunamayan bordro yaklaşık değerle hesaplanmaz.</summary>
public sealed class PayrollOutcome
{
    private PayrollOutcome(PayrollStatement? statement, IReadOnlyList<PayrollRefusal> refusals) =>
        (Statement, Refusals) = (statement, refusals);

    public PayrollStatement? Statement { get; }

    public IReadOnlyList<PayrollRefusal> Refusals { get; }

    [MemberNotNullWhen(true, nameof(Statement))]
    public bool IsCalculated => Statement is not null;

    internal static PayrollOutcome Calculated(PayrollStatement statement) => new(statement, []);

    internal static PayrollOutcome Refused(params IReadOnlyList<PayrollRefusal> refusals) => new(null, refusals);
}
