using System.Security.Cryptography;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Domain.Documents;
using Ekipzen.Infrastructure.Personnel;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Documents;

/// <summary>Belgenin satırı ile gösterilen hali arasındaki tek eşleme; metinler burada şifrelenir ve açılır.</summary>
public sealed class EmployeeDocumentMapper(
    PersonalDataProtector protector, ILogger<EmployeeDocumentMapper> logger)
{
    private const string Description = "Document.Description";
    private const string FileName = "Document.FileName";
    private const string Reason = "Document.WithdrawalReason";
    private const string Message = "Document.MessageToEmployee";

    /// <param name="details">Doğrulanmış bilgi.</param>
    /// <param name="document">Yazılacak satır.</param>
    public void WriteDetails(DocumentDetails details, EmployeeDocument document)
    {
        document.TypeCode = details.Type!;
        document.ExpiresOn = details.ExpiresOn;
        document.DescriptionProtected = ProtectDescription(details.Description);
    }

    public string? ProtectDescription(string? description) => protector.Protect(description, Description);

    public string ProtectMessage(string message) => protector.Protect(message, Message)!;

    public DocumentDetails ReadDetails(EmployeeDocument document) => new()
    {
        Type = document.TypeCode,
        ExpiresOn = document.ExpiresOn,
        Description = protector.Unprotect(document.DescriptionProtected, Description),
    };

    public string ProtectFileName(string fileName) => protector.Protect(fileName, FileName)!;

    public string ReadFileName(EmployeeDocument document) => ReadFileName(document.FileNameProtected);

    public string ReadFileName(string fileNameProtected) => protector.Unprotect(fileNameProtected, FileName)!;

    public string ProtectReason(string reason) => protector.Protect(reason, Reason)!;

    /// <summary>
    /// Şifresi çözülemeyen kayıt da gelir, metinleri boş ve işaretli: listeden düşseydi belge hiç yokmuş sanılırdı,
    /// hata verseydi öteki belgelere de ulaşılamazdı.
    /// </summary>
    public EmployeeDocumentDto ToDto(EmployeeDocument document)
    {
        try
        {
            return Compose(
                document, ReadDetails(document), ReadFileName(document),
                protector.Unprotect(document.WithdrawalReasonProtected, Reason));
        }
        catch (CryptographicException ex)
        {
            logger.LogError(ex, "{DocumentId} numaralı belgenin kaydı bu firmanın anahtarlarıyla açılamadı.", document.Id);
            var details = new DocumentDetails { Type = document.TypeCode, ExpiresOn = document.ExpiresOn };
            return Compose(document, details, fileName: string.Empty, reason: null) with { Unreadable = true };
        }
    }

    /// <remarks>Şifresi çözülemeyen kayıt burada da işaretli gelir.</remarks>
    public DocumentSubmissionDto ToDto(DocumentSubmission submission)
    {
        var details = new DocumentDetails { Type = submission.TypeCode, ExpiresOn = submission.ExpiresOn };
        var dto = new DocumentSubmissionDto(
            submission.Id, details, FileName: string.Empty, submission.SizeBytes, AsUtc(submission.CreatedAtUtc),
            submission.Status, MessageToEmployee: null, submission.DocumentId);
        try
        {
            return dto with
            {
                Document = details with { Description = protector.Unprotect(submission.DescriptionProtected, Description) },
                FileName = ReadFileName(submission.FileNameProtected),
                MessageToEmployee = protector.Unprotect(submission.MessageToEmployeeProtected, Message),
            };
        }
        catch (CryptographicException ex)
        {
            logger.LogError(ex, "{SubmissionId} numaralı gönderinin kaydı bu firmanın anahtarlarıyla açılamadı.", submission.Id);
            return dto with { Unreadable = true };
        }
    }

    private static EmployeeDocumentDto Compose(
        EmployeeDocument document, DocumentDetails details, string fileName, string? reason) => new(
        document.Id,
        document.Version,
        details,
        fileName,
        document.SizeBytes,
        AsUtc(document.CreatedAtUtc),
        document.WithdrawnAtUtc is { } withdrawnAt
            ? new DocumentWithdrawal(AsUtc(withdrawnAt), reason ?? string.Empty)
            : null);

    /// <summary>Veritabanı saat dilimini saklamaz; belirtilmezse tarayıcı saati yerel sanar.</summary>
    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
