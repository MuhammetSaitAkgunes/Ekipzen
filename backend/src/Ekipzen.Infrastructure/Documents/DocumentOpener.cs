using System.Data;
using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Platform;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Documents;

/// <summary>
/// Özlük belgesinin dosyasını dışarı veren tek yer. Kimin aldığı, içerik dönmeden önce yazılır; yazılamazsa dosya
/// verilmez, istek hata alır.
/// </summary>
/// <remarks>
/// Satır, dosyanın kişiye verildiğini söyler: yarıda kalan indirme de önizleme de birer satırdır, art arda açılan belge
/// her seferinde yeni satır yazar. Bulunamayan ya da şifresi çözülemeyen dosya kimseye gitmediği için yazılmaz.
/// </remarks>
public sealed class DocumentOpener(
    TenantDbContext db,
    PlatformDbContext platform,
    DocumentFiles files,
    EmployeeDocumentMapper mapper,
    ICurrentUser user,
    ICurrentAccess access,
    TimeProvider clock)
{
    /// <returns>Dosya diskte yoksa <c>null</c>.</returns>
    public Task<DocumentFile?> OpenAsync(EmployeeDocument document, CancellationToken cancellationToken) =>
        OpenAsync(
            document.FileId, document.FileNameProtected, new OpenedFile(document.EmployeeId, DocumentId: document.Id), cancellationToken);

    /// <returns>Dosya diskte yoksa <c>null</c>.</returns>
    public Task<DocumentFile?> OpenAsync(DocumentSubmission submission, CancellationToken cancellationToken) =>
        OpenAsync(
            submission.FileId, submission.FileNameProtected, new OpenedFile(submission.EmployeeId, SubmissionId: submission.Id), cancellationToken);

    private async Task<DocumentFile?> OpenAsync(
        Guid fileId, string fileNameProtected, OpenedFile opened, CancellationToken cancellationToken)
    {
        if (await files.ReadAsync(fileId, cancellationToken) is not { } content)
        {
            return null;
        }

        var fileName = mapper.ReadFileName(fileNameProtected);
        var file = new DocumentFile(content, fileName, DocumentFormat.Of(fileName)!.ContentType);
        await RecordAsync(opened, cancellationToken);
        return file;
    }

    private async Task RecordAsync(OpenedFile opened, CancellationToken cancellationToken)
    {
        var userId = user.RequiredUserId;
        var account = await platform.Users.Where(u => u.Id == userId)
            .Select(u => new { u.DisplayName, Email = u.Email! })
            .SingleAsync(cancellationToken);

        // Okunan satır işlem bitene kadar değişemez: dosya elimizdeyken belge kalıcı olarak silindiyse verilmez, silme de
        // verilişin kaydı yazılmadan kesinleşmez.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        if (!await IsOnFileAsync(opened, cancellationToken))
        {
            throw new NotFoundException("Belge bulunamadı.");
        }

        db.Add(new DocumentOpening
        {
            EmployeeId = opened.EmployeeId,
            DocumentId = opened.DocumentId,
            SubmissionId = opened.SubmissionId,
            OpenedAtUtc = clock.GetUtcNow().UtcDateTime,
            OpenedByUserId = userId,
            OpenedByRole = access.Role,
            OpenedByEmail = account.Email.ToLowerInvariant(),
            OpenedByName = access.Role == AccessRole.Employee ? null : account.DisplayName,
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<bool> IsOnFileAsync(OpenedFile opened, CancellationToken cancellationToken) =>
        opened.DocumentId is { } documentId
            ? await db.Set<EmployeeDocument>().AnyAsync(d => d.Id == documentId, cancellationToken)
            : await db.Set<DocumentSubmission>().AnyAsync(s => s.Id == opened.SubmissionId, cancellationToken);

    private sealed record OpenedFile(int EmployeeId, int? DocumentId = null, int? SubmissionId = null);
}
