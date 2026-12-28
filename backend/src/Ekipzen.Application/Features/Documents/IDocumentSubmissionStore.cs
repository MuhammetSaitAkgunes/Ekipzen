using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Documents;

namespace Ekipzen.Application.Features.Documents;

/// <summary>Çalışanların kendi girişlerinden gönderdiği belgeler. Firma kabul edince özlük arşivine geçerler.</summary>
/// <remarks>
/// Personel bu firmada yoksa ya da belge o personelin değilse <see cref="NotFoundException"/>. Yinelenen istek aynı
/// sonucu döner, ikinci kez yazmaz. Çalışanın geri aldığı belge hiçbir listede görünmez ve açılmaz.
/// </remarks>
public interface IDocumentSubmissionStore
{
    /// <summary>Bir personelin gönderdikleri, en yenisi önce.</summary>
    Task<IReadOnlyList<DocumentSubmissionDto>> ListAsync(int employeeId, CancellationToken cancellationToken);

    /// <summary>Bütün firmada karar bekleyenler, en eskisi önce.</summary>
    Task<IReadOnlyList<PendingSubmissionDto>> ListPendingAsync(CancellationToken cancellationToken);

    /// <exception cref="ConflictException">
    /// Aynı gönderim başka bir içerikle kaydedilmiş ya da karar bekleyen belge sayısı sınırda.
    /// </exception>
    Task<DocumentSubmissionDto> SendAsync(
        int employeeId, Guid requestId, DocumentDetails details, UploadedFile file, CancellationToken cancellationToken);

    /// <summary>Çalışan, karar verilmemiş belgesinden vazgeçer; dosyası silinir.</summary>
    /// <exception cref="ConflictException">Firma karar vermiş.</exception>
    Task TakeBackAsync(int employeeId, int id, CancellationToken cancellationToken);

    /// <summary>Belgeyi arşive alır.</summary>
    /// <param name="employeeId">Belgeyi gönderen personel.</param>
    /// <param name="id">Gönderilen belge.</param>
    /// <param name="details">Arşive yazılacak bilgi; çalışanın seçtiği tür burada düzeltilmiş olabilir.</param>
    /// <param name="cancellationToken">İstek bırakılınca iptal olur.</param>
    /// <exception cref="ConflictException">Belge bu arada kapanmış.</exception>
    Task<DocumentSubmissionDto> AcceptAsync(
        int employeeId, int id, DocumentDetails details, CancellationToken cancellationToken);

    /// <param name="employeeId">Belgeyi gönderen personel.</param>
    /// <param name="id">Gönderilen belge.</param>
    /// <param name="message">Çalışanın okuyacağı neden.</param>
    /// <param name="cancellationToken">İstek bırakılınca iptal olur.</param>
    /// <exception cref="ConflictException">Belge bu arada kapanmış.</exception>
    Task<DocumentSubmissionDto> RejectAsync(int employeeId, int id, string message, CancellationToken cancellationToken);

    Task<DocumentFile> OpenAsync(int employeeId, int id, CancellationToken cancellationToken);
}

/// <param name="MessageToEmployee">Kabul edilmediyse nedeni; çalışan da okur.</param>
/// <param name="DocumentId">Kabul edildiyse arşivdeki belge.</param>
/// <param name="Unreadable">Kayıt bu firmanın anahtarlarıyla açılamadı; metinleri boştur.</param>
public sealed record DocumentSubmissionDto(
    int Id,
    DocumentDetails Document,
    string FileName,
    int SizeBytes,
    DateTime SentAtUtc,
    DocumentSubmissionStatus Status,
    string? MessageToEmployee,
    int? DocumentId,
    bool Unreadable = false)
{
    public override string ToString() => $"{nameof(DocumentSubmissionDto)} {Id}";
}

public sealed record PendingSubmissionDto(int EmployeeId, string FirstName, string LastName, DocumentSubmissionDto Submission)
{
    public override string ToString() => $"{nameof(PendingSubmissionDto)} {EmployeeId}";
}
