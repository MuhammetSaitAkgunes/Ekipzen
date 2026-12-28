using Ekipzen.Domain.Common;
using Ekipzen.Domain.Personnel;

namespace Ekipzen.Domain.Documents;

/// <summary>
/// Çalışanın kendi girişinden gönderdiği belge. Firma kabul edene kadar özlük arşivinde değildir; ayrı tabloda durduğu
/// için arşivi okuyan hiçbir sorgunun onu ayıklaması gerekmez. Kabul edilince aynı dosyayla bir
/// <see cref="EmployeeDocument"/> açılır, buradaki satır kimin ne zaman gönderdiğinin kaydı olarak kalır.
/// </summary>
public sealed class DocumentSubmission : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public required int EmployeeId { get; init; }

    public Employee? Employee { get; private set; }

    /// <summary>Yükleme formunun kendi numarası; aynı gönderim ikinci kez kaydedilmez.</summary>
    public required Guid UploadRequestId { get; init; }

    /// <summary>Çalışanın seçtiği tür. Firma kabul ederken düzeltebilir; düzeltilmişi arşivdeki belgededir.</summary>
    public required string TypeCode { get; init; }

    public DateOnly? ExpiresOn { get; init; }

    public string? DescriptionProtected { get; init; }

    public required string FileNameProtected { get; init; }

    public required Guid FileId { get; init; }

    public required int SizeBytes { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }

    public DocumentSubmissionStatus Status { get; private set; }

    public DateTime? ClosedAtUtc { get; private set; }

    public string? ClosedByUserId { get; private set; }

    /// <summary>Kabul edilmeyen belgenin nedeni; çalışan okur.</summary>
    public string? MessageToEmployeeProtected { get; private set; }

    /// <summary>Kabul edilince açılan arşiv kaydı.</summary>
    public EmployeeDocument? Document { get; private set; }

    public int? DocumentId { get; private set; }

    public void Accept(EmployeeDocument document, DateTime nowUtc, string userId)
    {
        Close(DocumentSubmissionStatus.Accepted, nowUtc, userId);
        Document = document;
    }

    public void Reject(string messageProtected, DateTime nowUtc, string userId)
    {
        Close(DocumentSubmissionStatus.Rejected, nowUtc, userId);
        MessageToEmployeeProtected = messageProtected;
    }

    /// <summary>Çalışan vazgeçti. Yanlışlıkla gönderilmiş olabilir; dosyası da silinir.</summary>
    public void TakeBack(DateTime nowUtc, string userId) => Close(DocumentSubmissionStatus.TakenBack, nowUtc, userId);

    private void Close(DocumentSubmissionStatus status, DateTime nowUtc, string userId)
    {
        if (Status != DocumentSubmissionStatus.Pending)
        {
            throw new InvalidOperationException("Yalnız bekleyen belge kapanır.");
        }

        (Status, ClosedAtUtc, ClosedByUserId) = (status, nowUtc, userId);
    }
}

public enum DocumentSubmissionStatus
{
    Pending,
    Accepted,
    Rejected,
    TakenBack,
}
