using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Documents;

public sealed class EmployeeDocumentStore(
    TenantDbContext db,
    DocumentFiles files,
    EmployeeDocumentMapper mapper,
    ICurrentUser user,
    TimeProvider clock,
    ILogger<EmployeeDocumentStore> logger) : IEmployeeDocumentStore
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<EmployeeDocumentDto>> ListAsync(int employeeId, CancellationToken cancellationToken)
    {
        await EnsureEmployeeAsync(employeeId, cancellationToken);
        var documents = await db.Set<EmployeeDocument>().AsNoTracking()
            .Where(d => d.EmployeeId == employeeId)
            .OrderByDescending(d => d.Id)
            .ToListAsync(cancellationToken);
        return documents.ConvertAll(mapper.ToDto);
    }

    /// <remarks>
    /// Önce dosya, sonra kayıt yazılır: kaydı olan belgenin dosyası hep vardır. Arada kesilirse geriye kimsenin
    /// ulaşamadığı şifreli bir dosya kalır, eksik bir belge değil.
    /// </remarks>
    public async Task<EmployeeDocumentDto> AddAsync(UploadDocumentCommand upload, CancellationToken cancellationToken)
    {
        await EnsureEmployeeAsync(upload.EmployeeId, cancellationToken);
        if (await FindSubmittedAsync(upload, cancellationToken) is { } submitted)
        {
            return submitted;
        }

        var document = new EmployeeDocument
        {
            EmployeeId = upload.EmployeeId,
            UploadRequestId = upload.RequestId,
            FileId = await files.WriteAsync(upload.File.Content, cancellationToken),
            FileNameProtected = mapper.ProtectFileName(upload.File.FileName),
            SizeBytes = upload.File.Content.Length,
            CreatedAtUtc = Now,
            CreatedByUserId = user.RequiredUserId,
        };
        mapper.WriteDetails(upload.Document, document);
        db.Add(document);
        try
        {
            // Dosya yazıldı; kişi bu anda vazgeçse de kayıt tamamlanır, yarısı kalmaz.
            await db.SaveChangesAsync(CancellationToken.None);
            return mapper.ToDto(document);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsRejected(ex))
        {
            files.Delete(document.FileId);
            db.ChangeTracker.Clear();
            if (SqlErrors.IsDuplicateKey(ex)
                && await FindSubmittedAsync(upload, cancellationToken) is { } concurrent)
            {
                return concurrent;
            }

            throw;
        }
        catch (Exception)
        {
            // Bağlantı kayıttan sonra kopmuş olabilir; o durumda dosyayı silmek belgeyi yok ederdi.
            logger.LogWarning("Belge kaydının sonucu bilinmiyor; {FileId} dosyası sahipsiz kalmış olabilir.", document.FileId);
            throw;
        }
    }

    public async Task<EmployeeDocumentDto> UpdateAsync(UpdateDocumentCommand update, CancellationToken cancellationToken)
    {
        var document = await FindActiveAsync(update.EmployeeId, update.DocumentId, cancellationToken);

        // Yanıtı ulaşmayan düzeltme eski sürümle yeniden gelir; sonucu zaten yazılmışsa çakışma değildir.
        if (mapper.ReadDetails(document) == update.Document)
        {
            return mapper.ToDto(document);
        }

        if (!document.Version.AsSpan().SequenceEqual(update.Version))
        {
            throw Changed();
        }

        mapper.WriteDetails(update.Document, document);
        document.UpdatedAtUtc = Now;
        document.UpdatedByUserId = user.RequiredUserId;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return mapper.ToDto(document);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Changed();
        }
    }

    public async Task<EmployeeDocumentDto> WithdrawAsync(
        WithdrawDocumentCommand withdrawal, CancellationToken cancellationToken)
    {
        var document = await FindAsync(withdrawal.EmployeeId, withdrawal.DocumentId, cancellationToken);
        if (document.WithdrawnAtUtc is not null)
        {
            return mapper.ToDto(document);
        }

        document.Withdraw(Now, user.RequiredUserId, mapper.ProtectReason(withdrawal.Reason!));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return mapper.ToDto(document);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Changed();
        }
    }

    public async Task<DocumentFile> OpenAsync(int employeeId, int documentId, CancellationToken cancellationToken)
    {
        var document = await FindActiveAsync(employeeId, documentId, cancellationToken);
        var content = await files.ReadAsync(document.FileId, cancellationToken);
        if (content is null)
        {
            logger.LogError("{DocumentId} numaralı belgenin {FileId} dosyası diskte yok.", documentId, document.FileId);
            throw new NotFoundException("Belgenin dosyası sunucuda bulunamadı. Bilgisi duruyor, dosyayı yeniden yükleyin.");
        }

        var fileName = mapper.ReadFileName(document);
        return new DocumentFile(content, fileName, DocumentFormat.Of(fileName)!.ContentType);
    }

    private static ConflictException Changed() => new(
        "Bu belge siz işlem yaparken başkası tarafından değiştirildi. Güncel halini görüp yeniden deneyin.",
        ErrorCodes.RecordChanged);

    private async Task EnsureEmployeeAsync(int employeeId, CancellationToken cancellationToken)
    {
        if (!await db.Set<Employee>().AnyAsync(e => e.Id == employeeId, cancellationToken))
        {
            throw new NotFoundException("Personel bulunamadı.");
        }
    }

    /// <summary>Personel numarası da aranır: belge numarası başka bir personelin sayfasından açılamaz.</summary>
    private async Task<EmployeeDocument> FindAsync(int employeeId, int documentId, CancellationToken cancellationToken) =>
        await db.Set<EmployeeDocument>()
            .FirstOrDefaultAsync(d => d.Id == documentId && d.EmployeeId == employeeId, cancellationToken)
        ?? throw new NotFoundException("Belge bulunamadı.");

    private async Task<EmployeeDocument> FindActiveAsync(
        int employeeId, int documentId, CancellationToken cancellationToken)
    {
        var document = await FindAsync(employeeId, documentId, cancellationToken);
        return document.WithdrawnAtUtc is null ? document : throw new NotFoundException("Bu belge geri çekilmiş.");
    }

    /// <summary>Bu gönderim daha önce kaydedilmişse onun sonucu, kaydedilmemişse <c>null</c>.</summary>
    private async Task<EmployeeDocumentDto?> FindSubmittedAsync(
        UploadDocumentCommand upload, CancellationToken cancellationToken)
    {
        var document = await db.Set<EmployeeDocument>().AsNoTracking()
            .FirstOrDefaultAsync(d => d.UploadRequestId == upload.RequestId, cancellationToken);
        if (document is null)
        {
            return null;
        }

        // Sessizce ilkini dönmek, kişinin sonradan seçtiği dosyayı kaydedilmiş gösterirdi.
        return await IsSameAsync(document, upload, cancellationToken)
            ? mapper.ToDto(document)
            : throw new ConflictException(
                "Bu form daha önce kaydedildi. Son değişiklikleriniz kaydedilmedi; belgeyi listeden düzeltin ya da yeni bir yükleme başlatın.",
                ErrorCodes.AlreadySubmitted);
    }

    private async Task<bool> IsSameAsync(
        EmployeeDocument document, UploadDocumentCommand upload, CancellationToken cancellationToken) =>
        document.EmployeeId == upload.EmployeeId
        && mapper.ReadDetails(document) == upload.Document
        && mapper.ReadFileName(document) == upload.File.FileName
        && document.SizeBytes == upload.File.Content.Length
        && (await files.ReadAsync(document.FileId, cancellationToken)).AsSpan().SequenceEqual(upload.File.Content);
}
