using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Documents;
using Ekipzen.Domain.Documents;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Documents;

/// <remarks>Her yazma önce personelin satırını kilitler: geri alma, kabul ve ret birbirinin arasına giremez.</remarks>
public sealed class DocumentSubmissionStore(
    TenantDbContext db,
    DocumentFiles files,
    DocumentOpener opener,
    EmployeeDocumentMapper mapper,
    ICurrentUser user,
    TimeProvider clock,
    ILogger<DocumentSubmissionStore> logger) : IDocumentSubmissionStore
{
    /// <summary>Bir kişinin girişi diski dolduramasın. Dosyasını tek oturuşta gönderen birine yetecek kadar da geniştir.</summary>
    private const int MaxPending = 20;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private IQueryable<DocumentSubmission> Visible =>
        db.Set<DocumentSubmission>().Where(s => s.Status != DocumentSubmissionStatus.TakenBack);

    public async Task<IReadOnlyList<DocumentSubmissionDto>> ListAsync(int employeeId, CancellationToken cancellationToken)
    {
        await db.EnsureEmployeeAsync(employeeId, cancellationToken);
        var submissions = await Visible.AsNoTracking()
            .Where(s => s.EmployeeId == employeeId)
            .OrderByDescending(s => s.Id)
            .ToListAsync(cancellationToken);
        return submissions.ConvertAll(mapper.ToDto);
    }

    public async Task<IReadOnlyList<PendingSubmissionDto>> ListPendingAsync(CancellationToken cancellationToken)
    {
        var submissions = await db.Set<DocumentSubmission>().AsNoTracking()
            .Include(s => s.Employee)
            .Where(s => s.Status == DocumentSubmissionStatus.Pending)
            .OrderBy(s => s.Id)
            .ToListAsync(cancellationToken);
        return submissions.ConvertAll(s =>
            new PendingSubmissionDto(s.EmployeeId, s.Employee!.FirstName, s.Employee.LastName, mapper.ToDto(s)));
    }

    /// <remarks>Dosya kayıttan önce yazılır: kaydı olan belgenin dosyası hep vardır.</remarks>
    public async Task<DocumentSubmissionDto> SendAsync(
        int employeeId, Guid requestId, DocumentDetails details, UploadedFile file, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        if (await FindSubmittedAsync(employeeId, requestId, details, file, cancellationToken) is { } submitted)
        {
            return submitted;
        }

        await EnsureRoomAsync(employeeId, cancellationToken);
        var submission = new DocumentSubmission
        {
            EmployeeId = employeeId,
            UploadRequestId = requestId,
            TypeCode = details.Type!,
            ExpiresOn = details.ExpiresOn,
            DescriptionProtected = mapper.ProtectDescription(details.Description),
            FileNameProtected = mapper.ProtectFileName(file.FileName),
            FileId = await files.WriteAsync(file.Content, cancellationToken),
            SizeBytes = file.Content.Length,
            CreatedAtUtc = Now,
            CreatedByUserId = user.RequiredUserId,
        };
        db.Add(submission);
        try
        {
            // Dosya yazıldı; kişi bu anda vazgeçse de kayıt tamamlanır, yarısı kalmaz.
            await db.SaveChangesAsync(CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);
            return mapper.ToDto(submission);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsRejected(ex))
        {
            files.Delete(submission.FileId);

            // Kendi gönderimi yukarıda aranmıştı: numara başka bir personelin formundan gelmiş.
            throw SqlErrors.IsDuplicateKey(ex) ? AlreadySubmitted() : ex;
        }
        catch (Exception)
        {
            // Bağlantı kayıttan sonra kopmuş olabilir; o durumda dosyayı silmek belgeyi yok ederdi.
            logger.LogWarning("Gönderilen belgenin sonucu bilinmiyor; {FileId} dosyası sahipsiz kalmış olabilir.", submission.FileId);
            throw;
        }
    }

    /// <remarks>
    /// Yanlışlıkla gönderilen özel bir fotoğraf olabilir; arşive hiç girmediği için dosyası silinir. Kaydı önce kapanır:
    /// arada kesilirse geriye açılamayan bir dosya kalır, yinelenen istek onu da siler.
    /// </remarks>
    public async Task TakeBackAsync(int employeeId, int id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        var submission = await FindAsync(db.Set<DocumentSubmission>(), employeeId, id, cancellationToken);
        if (submission.Status != DocumentSubmissionStatus.TakenBack)
        {
            EnsurePending(submission);
            submission.TakeBack(Now, user.RequiredUserId);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        files.Delete(submission.FileId);
    }

    public async Task<DocumentSubmissionDto> AcceptAsync(
        int employeeId, int id, DocumentDetails details, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        var submission = await FindAsync(Visible.Include(s => s.Document), employeeId, id, cancellationToken);

        // Yanıtı ulaşmayan kabul yeniden gelir; aynısı zaten yazılmışsa çakışma değildir.
        if (submission.Document is { } filed && mapper.ReadDetails(filed) == details)
        {
            return mapper.ToDto(submission);
        }

        EnsurePending(submission);
        var document = new EmployeeDocument
        {
            EmployeeId = employeeId,
            UploadRequestId = submission.UploadRequestId,
            FileId = submission.FileId,
            FileNameProtected = submission.FileNameProtected,
            SizeBytes = submission.SizeBytes,
            CreatedAtUtc = Now,
            CreatedByUserId = user.RequiredUserId,
        };
        mapper.WriteDetails(details, document);
        submission.Accept(document, Now, user.RequiredUserId);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return mapper.ToDto(submission);
    }

    public async Task<DocumentSubmissionDto> RejectAsync(
        int employeeId, int id, string message, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        var submission = await FindAsync(Visible, employeeId, id, cancellationToken);
        if (submission.Status == DocumentSubmissionStatus.Rejected && mapper.ToDto(submission).MessageToEmployee == message)
        {
            return mapper.ToDto(submission);
        }

        EnsurePending(submission);
        submission.Reject(mapper.ProtectMessage(message), Now, user.RequiredUserId);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return mapper.ToDto(submission);
    }

    public async Task<DocumentFile> OpenAsync(int employeeId, int id, CancellationToken cancellationToken)
    {
        var submission = await FindAsync(
            Visible.AsNoTracking().Include(s => s.Document), employeeId, id, cancellationToken);
        if (submission.Document?.WithdrawnAtUtc is not null)
        {
            throw new NotFoundException("Bu belge geri çekilmiş.");
        }

        if (await opener.OpenAsync(submission, cancellationToken) is not { } opened)
        {
            logger.LogError("{SubmissionId} numaralı gönderinin {FileId} dosyası diskte yok.", id, submission.FileId);
            throw new NotFoundException("Belgenin dosyası sunucuda bulunamadı.");
        }

        return opened;
    }

    /// <summary>Personel numarası da aranır: numara değiştirerek başkasının belgesine ulaşılamaz.</summary>
    private static async Task<DocumentSubmission> FindAsync(
        IQueryable<DocumentSubmission> submissions, int employeeId, int id, CancellationToken cancellationToken) =>
        await submissions.FirstOrDefaultAsync(s => s.Id == id && s.EmployeeId == employeeId, cancellationToken)
        ?? throw new NotFoundException("Belge bulunamadı.");

    private static void EnsurePending(DocumentSubmission submission)
    {
        if (submission.Status != DocumentSubmissionStatus.Pending)
        {
            throw new ConflictException(
                "Bu belge siz bakarken sonuçlandı. Güncel durumunu görüp yeniden deneyin.", ErrorCodes.RecordChanged);
        }
    }

    private async Task EnsureRoomAsync(int employeeId, CancellationToken cancellationToken)
    {
        var pending = await db.Set<DocumentSubmission>().CountAsync(
            s => s.EmployeeId == employeeId && s.Status == DocumentSubmissionStatus.Pending, cancellationToken);
        if (pending >= MaxPending)
        {
            throw new ConflictException(
                $"Firmanızın bakmasını bekleyen {pending} belgeniz var. Onlar sonuçlanınca yenisini gönderebilirsiniz.");
        }
    }

    /// <summary>Bu gönderim daha önce kaydedilmişse onun sonucu, kaydedilmemişse <c>null</c>.</summary>
    private async Task<DocumentSubmissionDto?> FindSubmittedAsync(
        int employeeId, Guid requestId, DocumentDetails details, UploadedFile file, CancellationToken cancellationToken)
    {
        var submission = await db.Set<DocumentSubmission>().AsNoTracking().FirstOrDefaultAsync(
            s => s.EmployeeId == employeeId && s.UploadRequestId == requestId, cancellationToken);
        if (submission is null)
        {
            return null;
        }

        var dto = mapper.ToDto(submission);
        var same = dto.Document == details && dto.FileName == file.FileName
            && await files.MatchesAsync(submission.FileId, file.Content, cancellationToken);
        return same ? dto : throw AlreadySubmitted();
    }

    private static ConflictException AlreadySubmitted() => new(
        "Bu form daha önce gönderildi. Son değişiklikleriniz gönderilmedi; listeye bakıp gerekirse yeniden başlayın.",
        ErrorCodes.AlreadySubmitted);
}
