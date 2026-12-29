using Ekipzen.Domain.Common;
using Ekipzen.Domain.Platform;

namespace Ekipzen.Domain.PayrollFiles;

public enum PayrollFileKind
{
    /// <summary>Personelin kart bilgileri, ücreti ve sigorta durumu.</summary>
    Employees,

    /// <summary>Kapanmış ayın puantajı.</summary>
    Timesheet,
}

/// <summary>
/// Müşavirin programına giden bir dosyanın bir kişiye verildiğinin kaydı. Yazıldıktan sonra değişmez ve silinmez,
/// veritabanı da buna izin vermez. Dosyanın içeriği hiçbir yerde saklanmaz.
/// </summary>
public sealed class PayrollFileDownload : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public required PayrollFileKind Kind { get; init; }

    /// <summary>Dosya biçiminin kodu; biçim sonradan kalksa da kayıt okunur.</summary>
    public required string Format { get; init; }

    /// <summary>Dosyanın ayının ilk günü.</summary>
    public required DateOnly Month { get; init; }

    /// <summary>Dosyadaki satır sayısı. Aynı ay çıkıp yeniden giren kişi iki satırdır.</summary>
    public required int RowCount { get; init; }

    public required DateTime DownloadedAtUtc { get; init; }

    public required string DownloadedByUserId { get; init; }

    public required AccessRole DownloadedByRole { get; init; }

    /// <summary>O andaki adı ve adresi: kişinin erişimi ya da hesabı sonradan değişse de kim olduğu buradan anlaşılır.</summary>
    public required string DownloadedByName { get; init; }

    public required string DownloadedByEmail { get; init; }
}
