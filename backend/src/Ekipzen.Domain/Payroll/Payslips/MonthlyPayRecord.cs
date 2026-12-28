using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Payroll.Payslips;

public enum MonthlyPayRecordKind
{
    /// <summary><see cref="MonthlyPayValues"/>.</summary>
    Entry,

    /// <summary>Müşavirin programındaki bordronun kalemleri (<see cref="StatementLine"/>).</summary>
    ExternalStatement,
}

/// <summary>
/// Kişinin bir ayı için elle yazılan ya da dosyadan gelen bordro bilgisi. Ayda her türden tek satır vardır ve düzeltilir;
/// onaylanan bordro değerleri kendi kaydına kopyaladığı için geçmişi burada tutulmaz.
/// </summary>
public sealed class MonthlyPayRecord : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public required int EmployeeId { get; init; }

    /// <summary>Ayın ilk günü.</summary>
    public required DateOnly Month { get; init; }

    public required MonthlyPayRecordKind Kind { get; init; }

    /// <summary>Tutarların bütünü, şifreli.</summary>
    public required string ValuesProtected { get; set; }

    public required DateTime UpdatedAtUtc { get; set; }

    public required string UpdatedByUserId { get; set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki kişinin düzeltmesi birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];
}
