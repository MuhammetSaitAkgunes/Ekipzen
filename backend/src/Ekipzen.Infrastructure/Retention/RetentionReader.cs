using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Retention;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Documents;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Retention;

/// <remarks>
/// Personel sayısından bağımsız, sabit sayıda sorgu. Önce kimde süresi dolan tür olduğu bulunur, belgelerin kendisi yalnız
/// istenen sayfadaki kişiler için okunur.
/// </remarks>
public sealed class RetentionReader(
    TenantDbContext db, RetentionSettings settings, RetentionSchedule schedule, EmployeeDocumentMapper mapper, TimeProvider clock)
    : IRetentionReader
{
    /// <summary>Kabul edilen gönderi arşivdeki belgenin kendisidir, ayrıca listelenmez.</summary>
    private IQueryable<DocumentSubmission> Submissions =>
        db.Set<DocumentSubmission>().AsNoTracking().Where(s => s.Status != DocumentSubmissionStatus.Accepted);

    public async Task<PagedResult<ExpiredPersonDto>> ListExpiredAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var years = await settings.YearsAsync(cancellationToken);
        var today = clock.TodayInTurkey();
        var due = (await FindLeftPeopleTypesAsync(today.AddYears(-years), cancellationToken))
            .Select(c => (c.EmployeeId, KeptUntil: schedule.KeptUntil(c.TypeCode, c.LeftOn, years, today)))
            .Where(c => c.KeptUntil < today)
            .GroupBy(c => c.EmployeeId, c => c.KeptUntil)
            .OrderBy(person => person.Min()).ThenBy(person => person.Key)
            .Select(person => person.Key)
            .ToList();
        var ids = due.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var people = await ReadPeopleAsync(ids, years, today, cancellationToken);
        return new PagedResult<ExpiredPersonDto>([.. ids.Where(people.ContainsKey).Select(id => people[id])], due.Count, page, pageSize);
    }

    public async Task<PagedResult<ErasureDto>> ListErasuresAsync(ListErasuresQuery query, CancellationToken cancellationToken)
    {
        var erasures = db.Set<DocumentErasure>().AsNoTracking();
        if (query.Unfinished)
        {
            erasures = erasures.Where(e => e.FileRemovedAtUtc == null);
        }

        var total = await erasures.CountAsync(cancellationToken);
        var items = await erasures.OrderByDescending(e => e.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(e => new ErasureDto(
                e.Id, e.EmployeeId, e.Employee!.FirstName, e.Employee.LastName, e.TypeCode, e.SubmissionId != null, e.KeptUntil,
                e.ApprovedAtUtc, e.ApprovedByName, e.ApprovedByEmail, e.FileRemovedAtUtc))
            .ToListAsync(cancellationToken);
        return new PagedResult<ErasureDto>(items, total, query.Page, query.PageSize);
    }

    /// <summary>Firmanın süresi dolmuş kişilerde hangi türlerin bulunduğu; yasal alt sınır henüz sorulmamıştır.</summary>
    private async Task<List<LeftPersonType>> FindLeftPeopleTypesAsync(DateOnly leftBy, CancellationToken cancellationToken)
    {
        // Çalışanın ayrılış günü boştur, karşılaştırmayı geçemez.
        var left = db.Set<Employee>().AsNoTracking().Where(e => e.TerminationDate <= leftBy);
        var documents = db.Set<EmployeeDocument>().AsNoTracking()
            .Join(left, d => d.EmployeeId, e => e.Id, (d, e) => new LeftPersonType(e.Id, e.TerminationDate!.Value, d.TypeCode));
        var submissions = Submissions
            .Join(left, s => s.EmployeeId, e => e.Id, (s, e) => new LeftPersonType(e.Id, e.TerminationDate!.Value, s.TypeCode));
        return
        [
            .. await documents.Distinct().ToListAsync(cancellationToken),
            .. await submissions.Distinct().ToListAsync(cancellationToken),
        ];
    }

    private async Task<Dictionary<int, ExpiredPersonDto>> ReadPeopleAsync(
        List<int> ids, int years, DateOnly today, CancellationToken cancellationToken)
    {
        var documents = (await db.Set<EmployeeDocument>().AsNoTracking()
            .Where(d => ids.Contains(d.EmployeeId)).OrderBy(d => d.Id).ToListAsync(cancellationToken)).ToLookup(d => d.EmployeeId);
        var submissions = (await Submissions
            .Where(s => ids.Contains(s.EmployeeId)).OrderBy(s => s.Id).ToListAsync(cancellationToken)).ToLookup(s => s.EmployeeId);

        // Kişi en son okunur: belgeler okunurken yeniden işe alınmışsa listeye girmez.
        var people = await db.Set<Employee>().AsNoTracking()
            .Where(e => ids.Contains(e.Id) && e.TerminationDate != null)
            .Select(e => new { e.Id, e.FirstName, e.LastName, LeftOn = e.TerminationDate!.Value })
            .ToListAsync(cancellationToken);
        return people
            .Select(e => new ExpiredPersonDto(e.Id, e.FirstName, e.LastName, e.LeftOn,
            [
                .. documents[e.Id].Where(d => IsOver(d.TypeCode, e.LeftOn)).Select(d => ToDto(d, KeptUntil(d.TypeCode, e.LeftOn))),
                .. submissions[e.Id].Where(s => IsOver(s.TypeCode, e.LeftOn)).Select(s => ToDto(s, KeptUntil(s.TypeCode, e.LeftOn))),
            ]))
            .Where(person => person.Documents.Count > 0)
            .ToDictionary(person => person.EmployeeId);

        DateOnly KeptUntil(string typeCode, DateOnly leftOn) => schedule.KeptUntil(typeCode, leftOn, years, today);
        bool IsOver(string typeCode, DateOnly leftOn) => schedule.IsOver(typeCode, leftOn, years, today);
    }

    private ExpiredDocumentDto ToDto(EmployeeDocument document, DateOnly keptUntil)
    {
        var read = mapper.ToDto(document);
        return new ExpiredDocumentDto(
            read.Id, read.Withdrawal is null ? ExpiredDocumentState.OnFile : ExpiredDocumentState.Withdrawn, read.Version,
            document.TypeCode, read.FileName, read.UploadedAtUtc, keptUntil, read.Unreadable);
    }

    private ExpiredDocumentDto ToDto(DocumentSubmission submission, DateOnly keptUntil)
    {
        var read = mapper.ToDto(submission);
        var state = StateOf(submission.Status)!.Value;
        return new ExpiredDocumentDto(
            read.Id, state, Version: null, submission.TypeCode,
            state == ExpiredDocumentState.SubmissionTakenBack ? null : read.FileName, read.SentAtUtc, keptUntil, read.Unreadable);
    }

    /// <summary>Gönderinin listedeki hali. Kabul edilen boştur: o artık arşivdeki belgedir.</summary>
    internal static ExpiredDocumentState? StateOf(DocumentSubmissionStatus status) => status switch
    {
        DocumentSubmissionStatus.Pending => ExpiredDocumentState.SubmissionPending,
        DocumentSubmissionStatus.Rejected => ExpiredDocumentState.SubmissionRejected,
        DocumentSubmissionStatus.TakenBack => ExpiredDocumentState.SubmissionTakenBack,
        _ => null,
    };

    private sealed record LeftPersonType(int EmployeeId, DateOnly LeftOn, string TypeCode);
}
