using Ekipzen.Domain.Common;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Platform;

namespace Ekipzen.Domain.Documents;

/// <summary>
/// Bir özlük belgesinin dosyasının bir kişiye verildiğinin kaydı. Yazıldıktan sonra değişmez ve silinmez; veritabanı da
/// buna izin vermez. Belgenin adı burada durmaz, türü belgenin kendisinden okunur.
/// </summary>
public sealed class DocumentOpening : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>Belgenin sahibi olan personel; açan kişi değil.</summary>
    public required int EmployeeId { get; init; }

    public Employee? Employee { get; private set; }

    /// <summary>Arşivdeki belge. Çalışanın gönderdiği haliyle açıldıysa boştur.</summary>
    public int? DocumentId { get; init; }

    public EmployeeDocument? Document { get; private set; }

    /// <summary>Çalışanın gönderdiği belge. Arşivden açıldıysa boştur.</summary>
    public int? SubmissionId { get; init; }

    public DocumentSubmission? Submission { get; private set; }

    public required DateTime OpenedAtUtc { get; init; }

    public required string OpenedByUserId { get; init; }

    /// <summary>Kişinin o andaki rolü; aynı kişi firmada hem yetkili hem çalışan olabilir.</summary>
    public required AccessRole OpenedByRole { get; init; }

    /// <summary>
    /// O andaki adresi. Kişinin erişimi ya da hesabı sonradan değişse de kim olduğu buradan anlaşılır.
    /// </summary>
    public required string OpenedByEmail { get; init; }

    /// <summary>
    /// O andaki adı. Çalışan kendi belgesini açtıysa boştur: hesabındaki adı başka bir firma yazmış olabilir, kendisi
    /// zaten <see cref="Employee"/> kaydındadır.
    /// </summary>
    public string? OpenedByName { get; init; }
}
