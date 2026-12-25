using Ekipzen.Application.Features.Documents;
using Ekipzen.Domain.Documents;
using Ekipzen.Infrastructure.Personnel;

namespace Ekipzen.Infrastructure.Documents;

/// <summary>Belgenin satırı ile gösterilen hali arasındaki tek eşleme; metinler burada şifrelenir ve açılır.</summary>
public sealed class EmployeeDocumentMapper(PersonalDataProtector protector)
{
    private const string Description = "Document.Description";
    private const string FileName = "Document.FileName";
    private const string Reason = "Document.WithdrawalReason";

    /// <param name="details">Doğrulanmış bilgi.</param>
    /// <param name="document">Yazılacak satır.</param>
    public void WriteDetails(DocumentDetails details, EmployeeDocument document)
    {
        document.TypeCode = details.Type!;
        document.ExpiresOn = details.ExpiresOn;
        document.DescriptionProtected = protector.Protect(details.Description, Description);
    }

    public DocumentDetails ReadDetails(EmployeeDocument document) => new()
    {
        Type = document.TypeCode,
        ExpiresOn = document.ExpiresOn,
        Description = protector.Unprotect(document.DescriptionProtected, Description),
    };

    public string ProtectFileName(string fileName) => protector.Protect(fileName, FileName)!;

    public string ReadFileName(EmployeeDocument document) => protector.Unprotect(document.FileNameProtected, FileName)!;

    public string ProtectReason(string reason) => protector.Protect(reason, Reason)!;

    public EmployeeDocumentDto ToDto(EmployeeDocument document) => new(
        document.Id,
        document.Version,
        ReadDetails(document),
        ReadFileName(document),
        document.SizeBytes,
        AsUtc(document.CreatedAtUtc),
        document.WithdrawnAtUtc is { } withdrawnAt
            ? new DocumentWithdrawal(AsUtc(withdrawnAt), protector.Unprotect(document.WithdrawalReasonProtected, Reason)!)
            : null);

    /// <summary>Veritabanı saat dilimini saklamaz; belirtilmezse tarayıcı saati yerel sanar.</summary>
    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
