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

        // Onay yazıldı; kişi bu anda vazgeçse de dosyalar kaldırılır.
        return await FinishAsync(CancellationToken.None);
    }

    /// <remarks>
    /// Kaldırılmış sayılan dosyalara da bakılır: klasör yedekten geri konmuş ya da belge yanlış klasöre bakılırken silinmiş olabilir.
    /// </remarks>
    public async Task<ErasureResultDto> FinishAsync(CancellationToken cancellationToken)
    {
        var erased = await ReadErasedFilesAsync(cancellationToken);
        if (erased.Count == 0)
        {
            return new ErasureResultDto(0);
        }

        if (TryFindOnDisk(erased) is not { } onDisk)
        {
            return new ErasureResultDto(erased.Count(e => !e.IsRemoved));
        }

        var remaining = erased.Where(e => onDisk.Contains(e.FileId) && !TryRemove(e)).Select(e => e.ErasureId).ToHashSet();
        await RecordRemovedAsync(erased.FindAll(e => !e.IsRemoved && !remaining.Contains(e.ErasureId)), onDisk);
        return new ErasureResultDto(remaining.Count);
    }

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
        var seenStates = request.Submissions.DistinctBy(s => s.Id).ToDictionary(s => s.Id, s => s.State);
        var documents = await db.Set<EmployeeDocument>().WithErased()
            .Where(d => d.EmployeeId == request.EmployeeId && seen.Keys.Contains(d.Id)).ToListAsync(cancellationToken);
        var submissions = await db.Set<DocumentSubmission>().WithErased()
            .Where(s => s.EmployeeId == request.EmployeeId && seenStates.Keys.Contains(s.Id)).ToListAsync(cancellationToken);
        if (documents.Count != seen.Count || submissions.Count != seenStates.Count)
        {
            throw new NotFoundException("Belge bulunamadı.");
        }

        documents.RemoveAll(d => d.ErasedAtUtc is not null);
        submissions.RemoveAll(s => s.ErasedAtUtc is not null);
        if (documents.Exists(d => !d.Version.AsSpan().SequenceEqual(seen[d.Id]))
            || submissions.Exists(s => RetentionReader.StateOf(s.Status) != seenStates[s.Id]))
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

    private Task<List<ErasedFile>> ReadErasedFilesAsync(CancellationToken cancellationToken)
    {
        // Çalışanın geri aldığı gönderinin dosyası o gün silinmiştir; yokluğu olağandır.
        var takenBack = db.Set<DocumentSubmission>().WithErased().Where(s => s.Status == DocumentSubmissionStatus.TakenBack);
        return db.Set<DocumentErasure>().AsNoTracking()
            .Select(e => new ErasedFile(e.Id, e.FileId, e.FileRemovedAtUtc != null, takenBack.Any(s => s.Id == e.SubmissionId)))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Dosyası olmayan da kaldırılmış sayılır: önceki istek onu kaldırıp bunu yazamadan kesilmiş olabilir.</summary>
    private async Task RecordRemovedAsync(List<ErasedFile> removed, HashSet<Guid> onDisk)
    {
        if (removed.Count == 0)
        {
            return;
        }

        foreach (var file in removed.Where(e => !e.IsTakenBack && !onDisk.Contains(e.FileId)))
        {
            logger.LogWarning(
                "{ErasureId} numaralı silmenin {FileId} dosyası yerinde yoktu. Yarıda kesilmiş bir silme değilse belge klasörünün yolu yanlış olabilir.",
                file.ErasureId, file.FileId);
        }

        DateTime? now = clock.GetUtcNow().UtcDateTime;
        var ids = removed.ConvertAll(e => e.ErasureId);

        // Koşul ikinci kez de sorulur: aynı anda tamamlayan iki istekten yalnız biri yazar.
        await db.Set<DocumentErasure>().Where(e => ids.Contains(e.Id) && e.FileRemovedAtUtc == null)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.FileRemovedAtUtc, now), CancellationToken.None);
    }

    /// <summary>Klasör okunamıyorsa boştur: disk bağlı değildir, hiçbir dosya kaldırılmış sayılmaz.</summary>
    private HashSet<Guid>? TryFindOnDisk(List<ErasedFile> erased)
    {
        try
        {
            return files.FindExisting(erased.Select(e => e.FileId));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Belge klasörü okunamadı; silinen belgelerin dosyaları bekliyor.");
            return null;
        }
    }

    /// <remarks>Windows'ta dosyayı o anda başka bir program ya da indirme okuyorsa da buraya düşer; dosya bekler.</remarks>
    private bool TryRemove(ErasedFile file)
    {
        try
        {
            files.Delete(file.FileId);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "{ErasureId} numaralı silmenin {FileId} dosyası diskten kaldırılamadı.", file.ErasureId, file.FileId);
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
        "Seçtiklerinizden birinin saklama süresi dolmamış ya da kişi yeniden çalışıyor. Hiçbiri silinmedi, listeye yeniden bakın.",
        ErrorCodes.RetentionNotOver);

    private static ConflictException Changed() => new(
        "Seçtiklerinizden biri siz bakarken değişti. Hiçbiri silinmedi, listeye yeniden bakın.", ErrorCodes.RecordChanged);

    private sealed record ErasedFile(int ErasureId, Guid FileId, bool IsRemoved, bool IsTakenBack);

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
