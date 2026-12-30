using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Retention;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Documents;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Retention;

/// <summary>Saklama süresi dolan belgeyi kalıcı olarak silen tek yer.</summary>
/// <remarks>
/// Önce veritabanı, sonra disk. Kayıt kesinleşmeden dosyaya dokunulmaz: tersi, kaydı duran ama dosyası olmayan bir belge
/// bırakabilirdi. Arada kesilirse belge silinmiştir, yalnız dosyası kalmıştır; <see cref="FinishAsync"/> ya da aynı isteğin
/// yinelenmesi onu da kaldırır.
/// </remarks>
public sealed class DocumentEraser(
    TenantDbContext db,
    PlatformDbContext platform,
    RetentionSettings settings,
    RetentionSchedule schedule,
    DocumentFiles files,
    ICurrentUser user,
    TimeProvider clock,
    ILogger<DocumentEraser> logger) : IDocumentEraser
{
    public async Task<ErasureResultDto> EraseAsync(EraseDocumentsCommand request, CancellationToken cancellationToken)
    {
        await ApproveAsync(request, cancellationToken);
        var documentIds = request.Documents.Select(d => (int?)d.Id).ToList();
        var submissionIds = request.Submissions.Select(id => (int?)id).ToList();

        // Onay yazıldı; kişi bu anda vazgeçse de dosyalar kaldırılır.
        return await RemoveFilesAsync(
            db.Set<DocumentErasure>().Where(e => documentIds.Contains(e.DocumentId) || submissionIds.Contains(e.SubmissionId)),
            CancellationToken.None);
    }

    public Task<ErasureResultDto> FinishAsync(CancellationToken cancellationToken) =>
        RemoveFilesAsync(db.Set<DocumentErasure>(), cancellationToken);

    /// <remarks>
    /// Personelin satırı kilitlidir: ikinci silme, kabul, ret ve ayrılış tarihini değiştiren yeniden işe alma sırasını bekler.
    /// Kilitlemeyen belge düzeltmesi ve geri çekme, belgenin sürümünde karşılaşır.
    /// </remarks>
    private async Task ApproveAsync(EraseDocumentsCommand request, CancellationToken cancellationToken)
    {
        var approver = await ReadApproverAsync(cancellationToken);
        await using var transaction = await db.LockEmployeeAsync(request.EmployeeId, cancellationToken);
        var chosen = await ReadChosenAsync(request, cancellationToken);
        if (chosen.IsEmpty)
        {
            return;
        }

        var erasures = await PrepareAsync(request.EmployeeId, chosen, approver, cancellationToken);
        await UnlinkLettersAsync(request.EmployeeId, chosen, cancellationToken);
        chosen.Erase(approver.AtUtc);
        db.AddRange(erasures);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Changed();
        }
    }

    /// <summary>Seçilenlerden henüz silinmemiş olanlar; yinelenen istekte hiçbiri kalmaz.</summary>
    private async Task<Chosen> ReadChosenAsync(EraseDocumentsCommand request, CancellationToken cancellationToken)
    {
        var seen = request.Documents.DistinctBy(d => d.Id).ToDictionary(d => d.Id, d => d.Version);
        var submissionIds = request.Submissions.Distinct().ToList();
        var documents = await db.Set<EmployeeDocument>().WithErased()
            .Where(d => d.EmployeeId == request.EmployeeId && seen.Keys.Contains(d.Id)).ToListAsync(cancellationToken);
        var submissions = await db.Set<DocumentSubmission>().WithErased()
            .Where(s => s.EmployeeId == request.EmployeeId && submissionIds.Contains(s.Id)).ToListAsync(cancellationToken);
        if (documents.Count != seen.Count || submissions.Count != submissionIds.Count)
        {
            throw new NotFoundException("Belge bulunamadı.");
        }

        documents.RemoveAll(d => d.ErasedAtUtc is not null);
        submissions.RemoveAll(s => s.ErasedAtUtc is not null);
        if (documents.Exists(d => !d.Version.AsSpan().SequenceEqual(seen[d.Id]))
            || submissions.Exists(s => s.Status == DocumentSubmissionStatus.Accepted))
        {
            throw Changed();
        }

        var ids = documents.ConvertAll(d => (int?)d.Id);
        return new Chosen(
            documents, submissions, await db.Set<DocumentSubmission>().Where(s => ids.Contains(s.DocumentId)).ToListAsync(cancellationToken));
    }

    /// <summary>Süreleri kilit altında yeniden hesaplar ve silinecek her dosyanın kaydını hazırlar.</summary>
    private async Task<List<DocumentErasure>> PrepareAsync(
        int employeeId, Chosen chosen, Approver approver, CancellationToken cancellationToken)
    {
        var years = await settings.YearsAsync(cancellationToken);
        var today = clock.TodayInTurkey();
        var leftOn = await db.Set<Employee>().Where(e => e.Id == employeeId).Select(e => e.TerminationDate).SingleAsync(cancellationToken)
            ?? throw NotOver();
        List<DocumentErasure> erasures =
        [
            .. chosen.Documents.Select(d => Record(d.TypeCode, d.FileId, documentId: d.Id)),
            .. chosen.Submissions.Select(s => Record(s.TypeCode, s.FileId, submissionId: s.Id)),
        ];
        return erasures.Exists(e => e.KeptUntil >= today) ? throw NotOver() : erasures;

        DocumentErasure Record(string typeCode, Guid fileId, int? documentId = null, int? submissionId = null) => new()
        {
            EmployeeId = employeeId,
            DocumentId = documentId,
            SubmissionId = submissionId,
            TypeCode = typeCode,
            FileId = fileId,
            KeptUntil = schedule.KeptUntil(typeCode, leftOn, years, today),
            ApprovedAtUtc = approver.AtUtc,
            ApprovedByUserId = approver.UserId,
            ApprovedByName = approver.Name,
            ApprovedByEmail = approver.Email,
        };
    }

    /// <summary>İcra kaydı kalır, silinen yazısına bağlantısı kalkar.</summary>
    private async Task UnlinkLettersAsync(int employeeId, Chosen chosen, CancellationToken cancellationToken)
    {
        var ids = chosen.Documents.ConvertAll(d => (int?)d.Id);
        var garnishments = await db.Set<Garnishment>()
            .Where(g => g.EmployeeId == employeeId && ids.Contains(g.DocumentId)).ToListAsync(cancellationToken);
        garnishments.ForEach(g => g.DocumentId = null);
    }

    /// <summary>Dosyası zaten olmayan da kaldırılmış sayılır: önceki istek onu kaldırıp bunu yazamadan kesilmiş olabilir.</summary>
    private async Task<ErasureResultDto> RemoveFilesAsync(IQueryable<DocumentErasure> erasures, CancellationToken cancellationToken)
    {
        var waiting = await erasures.AsNoTracking().Where(e => e.FileRemovedAtUtc == null)
            .Select(e => new { e.Id, e.FileId }).ToListAsync(cancellationToken);
        var removed = waiting.FindAll(e => TryRemove(e.Id, e.FileId)).ConvertAll(e => e.Id);
        if (removed.Count > 0)
        {
            DateTime? now = clock.GetUtcNow().UtcDateTime;

            // Koşul ikinci kez de sorulur: aynı anda tamamlayan iki istekten yalnız biri yazar.
            await db.Set<DocumentErasure>().Where(e => removed.Contains(e.Id) && e.FileRemovedAtUtc == null)
                .ExecuteUpdateAsync(set => set.SetProperty(e => e.FileRemovedAtUtc, now), CancellationToken.None);
        }

        return new ErasureResultDto(waiting.Count - removed.Count);
    }

    /// <remarks>Firmanın klasörü hiç yoksa disk bağlı değildir; dosya kaldırılmış sayılmaz, bekler.</remarks>
    private bool TryRemove(int erasureId, Guid fileId)
    {
        try
        {
            files.Delete(fileId);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "{ErasureId} numaralı silmenin {FileId} dosyası diskten kaldırılamadı.", erasureId, fileId);
            return false;
        }
    }

    private async Task<Approver> ReadApproverAsync(CancellationToken cancellationToken)
    {
        var userId = user.RequiredUserId;
        var account = await platform.Users.Where(u => u.Id == userId)
            .Select(u => new { u.DisplayName, Email = u.Email! })
            .SingleAsync(cancellationToken);
        return new Approver(userId, account.DisplayName, account.Email.ToLowerInvariant(), clock.GetUtcNow().UtcDateTime);
    }

    private static ConflictException NotOver() => new(
        "Hiçbir belge silinmedi: birinin saklama süresi dolmamış ya da kişi yeniden çalışıyor. Listeyi yenileyip bakın.",
        ErrorCodes.RetentionNotOver);

    private static ConflictException Changed() => new(
        "Hiçbir belge silinmedi: seçtiklerinizden biri siz bakarken değişti. Listeyi yenileyip bakın.", ErrorCodes.RecordChanged);

    private sealed record Approver(string UserId, string Name, string Email, DateTime AtUtc);

    /// <param name="Documents">Arşivden silinecekler.</param>
    /// <param name="Submissions">Arşive girmemiş gönderiler.</param>
    /// <param name="Filed">Silinecek arşiv belgelerinin geldiği gönderiler; ayrı dosyaları ve ayrı kayıtları yoktur.</param>
    private sealed record Chosen(
        List<EmployeeDocument> Documents, List<DocumentSubmission> Submissions, List<DocumentSubmission> Filed)
    {
        public bool IsEmpty => Documents.Count + Submissions.Count == 0;

        public void Erase(DateTime atUtc)
        {
            Documents.ForEach(d => d.Erase(atUtc));
            Submissions.ForEach(s => s.Erase(atUtc));
            Filed.ForEach(s => s.Erase(atUtc));
        }
    }
}
