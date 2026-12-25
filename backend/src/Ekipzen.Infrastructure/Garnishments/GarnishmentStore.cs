using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Garnishments;
using Ekipzen.Domain.Documents;
using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ekipzen.Infrastructure.Garnishments;

/// <remarks>
/// Her yazma önce personelin satırını kilitler: aynı personelin icra kayıtlarına yazan istekler birbirini
/// bekler. Sıra, yinelenen gönderim ve aynı dosya denetimi buna dayanır.
/// </remarks>
public sealed class GarnishmentStore(TenantDbContext db, ICurrentUser user, TimeProvider clock) : IGarnishmentStore
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<GarnishmentDto>> ListAsync(int employeeId, CancellationToken cancellationToken)
    {
        await EnsureEmployeeAsync(employeeId, cancellationToken);
        return await ReadListAsync(employeeId, cancellationToken);
    }

    public async Task<GarnishmentDto> CreateAsync(
        int employeeId, Guid requestId, GarnishmentCard card, CancellationToken cancellationToken)
    {
        await using var transaction = await LockAsync(employeeId, cancellationToken);
        if (await FindSubmittedAsync(employeeId, requestId, card, cancellationToken) is { } submitted)
        {
            return submitted;
        }

        await EnsureFileIsNewAsync(employeeId, card, exceptId: null, cancellationToken);

        var garnishment = new Garnishment
        {
            EmployeeId = employeeId,
            CreationRequestId = requestId,
            CreatedAtUtc = Now,
            CreatedByUserId = user.RequiredUserId,
        };
        await WriteAsync(card, garnishment, cancellationToken);
        db.Add(garnishment);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(garnishment);
    }

    public async Task<GarnishmentDto> UpdateAsync(
        int employeeId, int id, byte[] version, GarnishmentCard card, CancellationToken cancellationToken)
    {
        await using var transaction = await LockAsync(employeeId, cancellationToken);
        var garnishment = await Of(employeeId).FirstOrDefaultAsync(g => g.Id == id, cancellationToken)
            ?? throw new NotFoundException("İcra kaydı bulunamadı.");

        // Yanıtı ulaşmayan düzeltme eski sürümle yeniden gelir; sonucu zaten yazılmışsa çakışma değildir.
        if (GarnishmentCardMapper.Read(garnishment) == card)
        {
            return ToDto(garnishment);
        }

        if (!garnishment.Version.AsSpan().SequenceEqual(version))
        {
            throw new ConflictException(
                "Bu kayıt siz düzeltirken değiştirildi. Güncel kaydı açıp düzeltmenizi yeniden yapın.",
                ErrorCodes.RecordChanged,
                id);
        }

        await EnsureFileIsNewAsync(employeeId, card, id, cancellationToken);
        await WriteAsync(card, garnishment, cancellationToken);
        MarkUpdated(garnishment);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDto(garnishment);
    }

    public async Task<IReadOnlyList<GarnishmentDto>> ReorderAsync(
        int employeeId, IReadOnlyList<int> seen, IReadOnlyList<int> wanted, CancellationToken cancellationToken)
    {
        await using var transaction = await LockAsync(employeeId, cancellationToken);
        var queue = await Of(employeeId)
            .Where(g => g.SortOrder != null)
            .OrderBy(g => g.SortOrder)
            .ToListAsync(cancellationToken);
        var current = queue.Select(g => g.Id).ToList();

        // Yanıtı ulaşmayan sıralama yinelenince sıra zaten istenen gibidir.
        if (!current.SequenceEqual(wanted))
        {
            if (!current.SequenceEqual(seen))
            {
                throw new ConflictException(
                    "İcra dosyalarının sırası bu arada değişti. Güncel sırayı görüp yeniden deneyin.",
                    ErrorCodes.RecordChanged);
            }

            Renumber(queue, wanted);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return await ReadListAsync(employeeId, cancellationToken);
    }

    /// <remarks>Yeni numaralar eskilerin hepsinden büyüktür; yazma sürerken iki dosya aynı numarada buluşmaz.</remarks>
    private void Renumber(List<Garnishment> queue, IReadOnlyList<int> wanted)
    {
        var last = queue[^1].SortOrder;
        var places = wanted.Index().ToDictionary(w => w.Item, w => w.Index);
        foreach (var garnishment in queue)
        {
            garnishment.SortOrder = last + 1 + places[garnishment.Id];
            MarkUpdated(garnishment);
        }
    }

    private async Task WriteAsync(GarnishmentCard card, Garnishment garnishment, CancellationToken cancellationToken)
    {
        // Bağlı belge sonradan geri çekildiyse kaydın öteki alanları yine düzeltilebilmeli.
        if (card.DocumentId is { } documentId && documentId != garnishment.DocumentId)
        {
            await EnsureLetterAsync(garnishment.EmployeeId, documentId, cancellationToken);
        }

        GarnishmentCardMapper.Write(card, garnishment);
        garnishment.SortOrder = card.Status == GarnishmentStatus.Closed
            ? null
            : garnishment.SortOrder ?? await NextOrderAsync(garnishment.EmployeeId, cancellationToken);
    }

    /// <summary>Kayda başka bir personelin belgesi, geri çekilmiş ya da başka türden bir belge bağlanamaz.</summary>
    private async Task EnsureLetterAsync(int employeeId, int documentId, CancellationToken cancellationToken)
    {
        var usable = await db.Set<EmployeeDocument>().AnyAsync(
            d => d.Id == documentId
                && d.EmployeeId == employeeId
                && d.TypeCode == GarnishmentCard.LetterDocumentType
                && d.WithdrawnAtUtc == null,
            cancellationToken);
        if (!usable)
        {
            throw new ValidationException([new ValidationFailure(
                $"{nameof(CreateGarnishmentCommand.Garnishment)}.{nameof(GarnishmentCard.DocumentId)}",
                "Seçilen yazı bu personelin arşivinde yok ya da geri çekilmiş. Başka bir yazı seçin.")]);
        }
    }

    private async Task<int> NextOrderAsync(int employeeId, CancellationToken cancellationToken) =>
        (await Of(employeeId).MaxAsync(g => g.SortOrder, cancellationToken) ?? 0) + 1;

    private void MarkUpdated(Garnishment garnishment)
    {
        garnishment.UpdatedAtUtc = Now;
        garnishment.UpdatedByUserId = user.RequiredUserId;
    }

    private async Task<IDbContextTransaction> LockAsync(int employeeId, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM Employees WITH (UPDLOCK) WHERE Id = {employeeId}", cancellationToken);
        await EnsureEmployeeAsync(employeeId, cancellationToken);
        return transaction;
    }

    private async Task EnsureEmployeeAsync(int employeeId, CancellationToken cancellationToken)
    {
        if (!await db.Set<Employee>().AnyAsync(e => e.Id == employeeId, cancellationToken))
        {
            throw new NotFoundException("Personel bulunamadı.");
        }
    }

    /// <summary>Bu gönderim daha önce kaydedilmişse onun sonucu, kaydedilmemişse <c>null</c>.</summary>
    private async Task<GarnishmentDto?> FindSubmittedAsync(
        int employeeId, Guid requestId, GarnishmentCard card, CancellationToken cancellationToken)
    {
        // Bütün firmada aranır: numara firmada tektir, başka bir personele gelen aynı gönderim de tanınmalı.
        var garnishment = await db.Set<Garnishment>().AsNoTracking()
            .FirstOrDefaultAsync(g => g.CreationRequestId == requestId, cancellationToken);
        if (garnishment is null)
        {
            return null;
        }

        if (garnishment.EmployeeId == employeeId && GarnishmentCardMapper.Read(garnishment) == card)
        {
            return ToDto(garnishment);
        }

        // Sessizce ilkini dönmek, kişinin sonradan yaptığı düzeltmeyi kaydedilmiş gösterirdi.
        throw new ConflictException(
            "Bu form daha önce kaydedildi. Son değişiklikleriniz kaydedilmedi, var olan kaydı düzeltin.",
            ErrorCodes.AlreadySubmitted,
            garnishment.Id);
    }

    /// <summary>Aynı yazıyı iki kişi ayrı ayrı girerse bordro ileride iki kez keserdi.</summary>
    private async Task EnsureFileIsNewAsync(
        int employeeId, GarnishmentCard card, int? exceptId, CancellationToken cancellationToken)
    {
        var existing = await Of(employeeId)
            .Where(g => g.Office == card.Office && g.FileNumber == card.FileNumber && g.Id != exceptId)
            .Select(g => (int?)g.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
        {
            throw new ConflictException(
                "Bu dairenin bu numaralı dosyası bu personelde zaten kayıtlı. Listedeki kaydı düzeltin.",
                ErrorCodes.GarnishmentExists,
                existing);
        }
    }

    private async Task<IReadOnlyList<GarnishmentDto>> ReadListAsync(int employeeId, CancellationToken cancellationToken) =>
        (await Of(employeeId).AsNoTracking()
            .OrderBy(g => g.SortOrder == null)
            .ThenBy(g => g.SortOrder)
            .ThenByDescending(g => g.ClosedOn)
            .ThenByDescending(g => g.Id)
            .ToListAsync(cancellationToken))
        .ConvertAll(ToDto);

    private IQueryable<Garnishment> Of(int employeeId) => db.Set<Garnishment>().Where(g => g.EmployeeId == employeeId);

    private static GarnishmentDto ToDto(Garnishment garnishment) =>
        new(garnishment.Id, garnishment.Version, GarnishmentCardMapper.Read(garnishment));
}
