using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Timesheets;

/// <remarks>
/// Her yazma önce personelin satırını kilitler (<see cref="EmployeeLock"/>); izne yazan da aynı satırı kilitler. Çakışan
/// gün ve yinelenen gönderim denetimleri buna dayanır.
/// </remarks>
public sealed class TimesheetStore(TenantDbContext db, TimesheetMapper mapper, ICurrentUser user, TimeProvider clock)
    : ITimesheetStore
{
    private const string StartDate = $"{nameof(AddTimesheetEntryCommand.Entry)}.{nameof(TimesheetEntryDetails.StartDate)}";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<TimesheetEntryDto> AddAsync(
        int employeeId, Guid requestId, TimesheetEntryDetails entry, ReplacedEntry? replaced, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        if (await FindSubmittedAsync(employeeId, requestId, entry, cancellationToken) is { } submitted)
        {
            return mapper.ToDto(submitted);
        }

        // Önce eskisi geri alınır: yerine geçen kayıt kendi eski haliyle çakışmasın.
        if (replaced is not null && !await WithdrawCoreAsync(employeeId, replaced.Id, replaced.Version, cancellationToken))
        {
            throw Changed(replaced.Id);
        }

        var written = new TimesheetEntry
        {
            EmployeeId = employeeId,
            CreationRequestId = requestId,
            Kind = entry.Kind!.Value,
            StartDate = entry.StartDate!.Value,
            EndDate = entry.EndDate!.Value,
            Minutes = entry.Minutes,
            MealDays = entry.MealDays,
            ReasonProtected = mapper.ProtectReason(entry.Reason),
            NoteProtected = mapper.ProtectNote(entry.Note),
            ReplacesId = replaced?.Id,
            CreatedAtUtc = Now,
            CreatedByUserId = user.RequiredUserId,
        };
        await EnsureEmployedAsync(written, cancellationToken);
        await EnsureFitsDayAsync(written, cancellationToken);
        await EnsureFreeAsync(written, cancellationToken);
        db.Add(written);
        await db.SaveNewAsync(() => FindSubmittedAsync(employeeId, requestId, entry, cancellationToken), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return mapper.ToDto(written);
    }

    public async Task WithdrawAsync(int employeeId, int id, byte[] version, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        if (await WithdrawCoreAsync(employeeId, id, version, cancellationToken))
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    /// <returns>Kayıt daha önce geri alınmışsa <c>false</c>.</returns>
    private async Task<bool> WithdrawCoreAsync(int employeeId, int id, byte[] version, CancellationToken cancellationToken)
    {
        var entry = await db.Set<TimesheetEntry>()
            .FirstOrDefaultAsync(e => e.Id == id && e.EmployeeId == employeeId, cancellationToken)
            ?? throw new NotFoundException("Puantaj kaydı bulunamadı.");
        if (entry.WithdrawnAtUtc is not null)
        {
            return false;
        }

        if (!entry.Version.AsSpan().SequenceEqual(version))
        {
            throw Changed(id);
        }

        entry.Withdraw(Now, user.RequiredUserId);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task EnsureEmployedAsync(TimesheetEntry entry, CancellationToken cancellationToken)
    {
        var employee = await db.Set<Employee>().AsNoTracking().Include(e => e.PastEmployments)
            .FirstAsync(e => e.Id == entry.EmployeeId, cancellationToken);
        var periods = EmploymentPeriod.Of(employee);
        var employed = entry.Kind == TimesheetEntryKind.MealDays
            ? periods.Any(p => p.Start <= entry.EndDate && (p.End is null || p.End >= entry.StartDate))
            : periods.Any(p => p.Contains(entry.StartDate) && p.Contains(entry.EndDate));
        if (!employed)
        {
            throw Invalid("Tarih, personelin çalıştığı bir dönemin içinde olmalı.");
        }
    }

    private async Task EnsureFitsDayAsync(TimesheetEntry entry, CancellationToken cancellationToken)
    {
        if (entry.Kind is not (TimesheetEntryKind.RestDayWork or TimesheetEntryKind.HolidayWork))
        {
            return;
        }

        var isRestDayWork = entry.Kind == TimesheetEntryKind.RestDayWork;
        if (!isRestDayWork && HolidayCalendar.Find(entry.StartDate) is null)
        {
            throw Invalid("Bu gün resmî tatil değil.");
        }

        var patterns = await db.Set<WorkPattern>().AsNoTracking().Include(p => p.Days)
            .Where(p => p.EmployeeId == null || p.EmployeeId == entry.EmployeeId).ToListAsync(cancellationToken);
        if (new WorkSchedule(patterns, entry.EmployeeId).DayOn(entry.StartDate)?.Kind == DayKind.WeeklyRest != isRestDayWork)
        {
            throw Invalid(isRestDayWork
                ? "Bu gün, personelin çalışma düzeninde hafta tatili değil."
                : "Bu gün hafta tatili. Çalışmayı hafta tatilinde çalışma olarak yazın.");
        }
    }

    private Task EnsureFreeAsync(TimesheetEntry entry, CancellationToken cancellationToken) =>
        entry.Kind == TimesheetEntryKind.MealDays
            ? EnsureOnlyOneAsync(entry, "Bu ayın yemek günü zaten yazılmış. Var olan kaydı düzeltin.", cancellationToken)
            : EnsureDaysFreeAsync(entry, cancellationToken);

    /// <summary>Eksik gün hiçbir kayıtla, çalışma ise eksik günle ve aynı türden çalışmayla aynı güne düşemez.</summary>
    private async Task EnsureDaysFreeAsync(TimesheetEntry entry, CancellationToken cancellationToken)
    {
        var leave = await db.Set<LeaveRequest>().AsNoTracking()
            .Where(r => r.EmployeeId == entry.EmployeeId && r.StartDate <= entry.EndDate && r.EndDate >= entry.StartDate
                && (r.Status == LeaveRequestStatus.Pending || r.Status == LeaveRequestStatus.Approved))
            .Select(r => new { r.Id, r.StartDate, r.EndDate })
            .FirstOrDefaultAsync(cancellationToken);
        if (leave is not null)
        {
            throw new ConflictException(
                $"Bu personelin {leave.StartDate:dd.MM.yyyy} - {leave.EndDate:dd.MM.yyyy} arasında izni var.",
                ErrorCodes.LeaveOverlaps,
                leave.Id);
        }

        var clash = await Overlapping(entry)
            .Where(e => e.Kind != TimesheetEntryKind.MealDays
                && (entry.Kind == TimesheetEntryKind.Absence || e.Kind == TimesheetEntryKind.Absence))
            .Select(e => new { e.Id, e.StartDate })
            .FirstOrDefaultAsync(cancellationToken);
        if (clash is not null)
        {
            throw Overlaps($"{clash.StartDate:dd.MM.yyyy} gününde başka bir puantaj kaydı var. Önce onu düzeltin.", clash.Id);
        }

        if (entry.Kind.IsWork())
        {
            await EnsureOnlyOneAsync(entry, "Bu güne aynı türden bir çalışma zaten yazılmış. Var olan kaydı düzeltin.", cancellationToken);
        }
    }

    private async Task EnsureOnlyOneAsync(TimesheetEntry entry, string message, CancellationToken cancellationToken)
    {
        var existing = await Overlapping(entry).Where(e => e.Kind == entry.Kind)
            .Select(e => (int?)e.Id).FirstOrDefaultAsync(cancellationToken);
        if (existing is { } id)
        {
            throw Overlaps(message, id);
        }
    }

    private IQueryable<TimesheetEntry> Overlapping(TimesheetEntry entry) => db.Set<TimesheetEntry>().AsNoTracking()
        .Where(e => e.EmployeeId == entry.EmployeeId && e.WithdrawnAtUtc == null
            && e.StartDate <= entry.EndDate && e.EndDate >= entry.StartDate);

    /// <summary>Bu gönderim daha önce kaydedilmişse onun kaydı, kaydedilmemişse <c>null</c>.</summary>
    private async Task<TimesheetEntry?> FindSubmittedAsync(
        int employeeId, Guid requestId, TimesheetEntryDetails entry, CancellationToken cancellationToken)
    {
        // Bütün firmada aranır: numara firmada tektir, başka bir personele gelen aynı gönderim de tanınmalı.
        var submitted = await db.Set<TimesheetEntry>().AsNoTracking()
            .FirstOrDefaultAsync(e => e.CreationRequestId == requestId, cancellationToken);
        return submitted is null || (submitted.EmployeeId == employeeId && mapper.ReadDetails(submitted) == entry)
            ? submitted
            : throw new ConflictException(
                "Bu form daha önce kaydedildi. Son değişiklikleriniz kaydedilmedi, var olan kayda bakın.",
                ErrorCodes.AlreadySubmitted,
                submitted.Id);
    }

    private static ConflictException Changed(int id) => new(
        "Bu kayıt siz bakarken değişti. Güncel puantaja bakıp yeniden deneyin.", ErrorCodes.RecordChanged, id);

    private static ConflictException Overlaps(string message, int id) => new(message, ErrorCodes.TimesheetEntryOverlaps, id);

    private static ValidationException Invalid(string message) => new([new ValidationFailure(StartDate, message)]);
}
