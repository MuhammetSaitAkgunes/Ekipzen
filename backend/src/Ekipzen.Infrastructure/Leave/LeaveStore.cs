using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Personnel;
using Ekipzen.Infrastructure.Personnel;
using Ekipzen.Infrastructure.Tenancy;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Leave;

/// <remarks>
/// Her yazma önce personelin satırını kilitler (<see cref="EmployeeLock"/>). Çakışan izin, bakiye ve yinelenen
/// gönderim denetimleri buna dayanır.
/// </remarks>
public sealed class LeaveStore(TenantDbContext db, LeaveMapper mapper, ICurrentUser user, TimeProvider clock) : ILeaveStore
{
    private const string StartDate = $"{nameof(CreateLeaveCommand.Leave)}.{nameof(LeaveDetails.StartDate)}";
    private const string EndDate = $"{nameof(CreateLeaveCommand.Leave)}.{nameof(LeaveDetails.EndDate)}";
    private const string MovementDate = $"{nameof(AdjustLeaveBalanceCommand.Movement)}.{nameof(LeaveAdjustment.Date)}";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<LeaveRequestDto> CreateAsync(
        int employeeId, Guid requestId, LeaveDetails leave, bool byEmployee, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        var days = await ReadDaysAsync(employeeId, cancellationToken);
        if (await FindSubmittedAsync(employeeId, requestId, leave, cancellationToken) is { } submitted)
        {
            return mapper.ToDto(submitted, days);
        }

        var type = LeaveCatalog.Find(leave.Type)!;
        var (start, end) = (leave.StartDate!.Value, leave.EndDate!.Value);
        EnsureCountable(days, type, start, end);
        var period = FindPeriod(await FindEmployeeAsync(employeeId, cancellationToken), start, end);
        await EnsureFreeAsync(employeeId, start, end, cancellationToken);
        await EnsureFollowsOpeningAsync(employeeId, type, period, start, cancellationToken);

        var request = new LeaveRequest
        {
            EmployeeId = employeeId,
            CreationRequestId = requestId,
            TypeProtected = mapper.ProtectType(type),
            IsAnnual = type.IsAnnual,
            StartDate = start,
            EndDate = end,
            NoteProtected = mapper.ProtectNote(leave.Note),
            RequestedByEmployee = byEmployee,
            CreatedAtUtc = Now,
            CreatedByUserId = user.RequiredUserId,
        };
        db.Add(request);
        await db.SaveNewAsync(() => FindSubmittedAsync(employeeId, requestId, leave, cancellationToken), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return mapper.ToDto(request, days);
    }

    public async Task<LeaveRequestDto> ApproveAsync(
        int employeeId, int id, byte[] version, bool allowOverdraft, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        var days = await ReadDaysAsync(employeeId, cancellationToken);
        var request = await FindAsync(employeeId, id, cancellationToken);
        if (!Changes(request, LeaveRequestStatus.Approved, version))
        {
            return mapper.ToDto(request, days);
        }

        var type = mapper.ReadType(request);
        EnsureCountable(days, type, request.StartDate, request.EndDate);
        var counted = days.Count(type, request.StartDate, request.EndDate)!.Value;
        if (type.IsAnnual)
        {
            if (!allowOverdraft)
            {
                await EnsureCoveredAsync(request, counted, cancellationToken);
            }

            Write(request, LeaveMovementKind.Usage, -counted);
        }

        request.Approve(counted, Now, user.RequiredUserId);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return mapper.ToDto(request, days);
    }

    public Task<LeaveRequestDto> RejectAsync(
        int employeeId, int id, byte[] version, LeaveClosingNotes notes, CancellationToken cancellationToken) =>
        CloseAsync(employeeId, id, version, LeaveRequestStatus.Rejected, request =>
            request.Reject(mapper.Protect(notes), Now, user.RequiredUserId), cancellationToken);

    public Task<LeaveRequestDto> CancelAsync(
        int employeeId, int id, byte[] version, LeaveClosingNotes notes, CancellationToken cancellationToken) =>
        CloseAsync(employeeId, id, version, LeaveRequestStatus.Cancelled, request =>
        {
            if (request is { Status: LeaveRequestStatus.Approved, IsAnnual: true, Days: { } used })
            {
                Write(request, LeaveMovementKind.UsageReversal, used);
            }

            request.Cancel(mapper.Protect(notes), Now, user.RequiredUserId);
        }, cancellationToken);

    public Task<LeaveRequestDto> TakeBackAsync(
        int employeeId, int id, byte[] version, CancellationToken cancellationToken) =>
        CloseAsync(employeeId, id, version, LeaveRequestStatus.Cancelled, request =>
        {
            if (request is not { Status: LeaveRequestStatus.Pending, RequestedByEmployee: true })
            {
                throw new ConflictException(
                    "Yalnız kendi istediğiniz ve henüz karar verilmemiş izni geri alabilirsiniz. Ötekiler için firmanıza başvurun.",
                    recordId: id);
            }

            request.Cancel(new LeaveClosingTexts(null, null), Now, user.RequiredUserId);
        }, cancellationToken);

    public async Task AdjustAsync(
        int employeeId, Guid requestId, LeaveAdjustment adjustment, CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        if (await IsSubmittedAsync(employeeId, requestId, adjustment, cancellationToken))
        {
            return;
        }

        var date = adjustment.Date!.Value;
        var period = FindPeriod(await FindEmployeeAsync(employeeId, cancellationToken), date, date, MovementDate);
        await EnsureFitsLedgerAsync(employeeId, period, adjustment, cancellationToken);
        db.Add(new LeaveMovement
        {
            EmployeeId = employeeId,
            Kind = adjustment.Kind!.Value,
            Date = date,
            Days = adjustment.Days!.Value,
            CreationRequestId = requestId,
            NoteProtected = mapper.ProtectMovementNote(adjustment.Note),
            CreatedAtUtc = Now,
            CreatedByUserId = user.RequiredUserId,
        });
        await db.SaveNewAsync(() => IsSubmittedAsync(employeeId, requestId, adjustment, cancellationToken), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<LeaveRequestDto> CloseAsync(
        int employeeId, int id, byte[] version, LeaveRequestStatus target, Action<LeaveRequest> close,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.LockEmployeeAsync(employeeId, cancellationToken);
        var days = await ReadDaysAsync(employeeId, cancellationToken);
        var request = await FindAsync(employeeId, id, cancellationToken);
        if (Changes(request, target, version))
        {
            close(request);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return mapper.ToDto(request, days);
    }

    /// <returns>Yanıtı ulaşmayan istek yinelenmişse, yani sonuç zaten yazılmışsa <c>false</c>.</returns>
    /// <exception cref="ConflictException">Talep okunduktan sonra değişmiş ya da bu geçiş yapılamaz.</exception>
    private static bool Changes(LeaveRequest request, LeaveRequestStatus target, byte[] version)
    {
        if (request.Status == target)
        {
            return false;
        }

        var allowed = request.Status == LeaveRequestStatus.Pending
            || (request.Status == LeaveRequestStatus.Approved && target == LeaveRequestStatus.Cancelled);
        if (!allowed || !request.Version.AsSpan().SequenceEqual(version))
        {
            throw new ConflictException(
                "Bu izin siz bakarken değişti. Güncel durumunu görüp yeniden deneyin.", ErrorCodes.RecordChanged, request.Id);
        }

        return true;
    }

    private void Write(LeaveRequest request, LeaveMovementKind kind, decimal days) => db.Add(new LeaveMovement
    {
        EmployeeId = request.EmployeeId,
        Kind = kind,
        Date = request.StartDate,
        Days = days,
        LeaveRequestId = request.Id,
        CreatedAtUtc = Now,
        CreatedByUserId = user.RequiredUserId,
    });

    private async Task<LeaveDays> ReadDaysAsync(int employeeId, CancellationToken cancellationToken) => new(new WorkSchedule(
        await db.Set<WorkPattern>().AsNoTracking().Include(p => p.Days)
            .Where(p => p.EmployeeId == null || p.EmployeeId == employeeId).ToListAsync(cancellationToken), employeeId));

    private async Task<Employee> FindEmployeeAsync(int employeeId, CancellationToken cancellationToken) =>
        await db.Set<Employee>().AsNoTracking().Include(e => e.PastEmployments)
            .FirstAsync(e => e.Id == employeeId, cancellationToken);

    private async Task<LeaveRequest> FindAsync(int employeeId, int id, CancellationToken cancellationToken) =>
        await db.Set<LeaveRequest>().FirstOrDefaultAsync(r => r.Id == id && r.EmployeeId == employeeId, cancellationToken)
        ?? throw new NotFoundException("İzin bulunamadı.");

    private static EmploymentPeriod FindPeriod(Employee employee, DateOnly start, DateOnly end, string field = StartDate) =>
        EmploymentPeriod.Of(employee).FirstOrDefault(p => p.Contains(start) && p.Contains(end))
        ?? throw Invalid(field, "Tarih, işyerinde çalışılan bir dönemin içinde olmalı.");

    private static void EnsureCountable(LeaveDays days, LeaveType type, DateOnly start, DateOnly end)
    {
        switch (days.FindGap(type, start, end))
        {
            case LeaveDaysGap.WorkPattern:
                throw Invalid(
                    StartDate, "Bu tarih için çalışma düzeni girilmemiş, izin günü sayılamıyor. Düzeni firma girer.");
            case LeaveDaysGap.HolidayCalendar:
                throw Invalid(
                    StartDate,
                    $"Resmî tatil takvimi {HolidayCalendar.FirstYear}-{HolidayCalendar.LastYear} yıllarını kapsıyor; bu izin sayılamıyor.");
        }

        if (days.Count(type, start, end) == 0)
        {
            throw Invalid(EndDate, "Seçilen günlerin hepsi tatil, düşülecek izin günü yok.");
        }
    }

    private async Task EnsureFreeAsync(int employeeId, DateOnly start, DateOnly end, CancellationToken cancellationToken)
    {
        var existing = await Active(employeeId)
            .Where(r => r.StartDate <= end && r.EndDate >= start)
            .Select(r => new { r.Id, r.StartDate, r.EndDate })
            .FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
        {
            throw new ConflictException(
                $"{existing.StartDate:dd.MM.yyyy} - {existing.EndDate:dd.MM.yyyy} arasında başka bir izin var.",
                ErrorCodes.LeaveOverlaps,
                existing.Id);
        }
    }

    /// <summary>Açılış bakiyesi o günün sonunda kalandır; öncesinde kullanılan izin zaten içindedir, iki kez düşerdi.</summary>
    private async Task EnsureFollowsOpeningAsync(
        int employeeId, LeaveType type, EmploymentPeriod period, DateOnly start, CancellationToken cancellationToken)
    {
        if (type.IsAnnual && await FindOpeningAsync(employeeId, period, cancellationToken) is { } opened && start <= opened)
        {
            throw Invalid(
                StartDate,
                $"Açılış bakiyesi {opened:dd.MM.yyyy} gününe ait; o güne kadarki yıllık izinler onun içinde.");
        }
    }

    /// <summary>Kazanılan ve kullanılan izinler, talebin başladığı günden itibaren bu kadar günü karşılıyor mu?</summary>
    private async Task EnsureCoveredAsync(LeaveRequest request, decimal days, CancellationToken cancellationToken)
    {
        var employee = await FindEmployeeAsync(request.EmployeeId, cancellationToken);
        var movements = await db.Set<LeaveMovement>().AsNoTracking()
            .Where(m => m.EmployeeId == request.EmployeeId).ToListAsync(cancellationToken);
        var account = LeaveAccount.Open(
            FindPeriod(employee, request.StartDate, request.EndDate), employee.BirthDate, movements, request.StartDate);
        var available = account.AvailableOn(request.StartDate);
        if (available < days)
        {
            throw new ConflictException(
                $"İzin {days:0.#} gün, bu tarihte kullanılabilecek bakiye {available:0.#} gün.",
                ErrorCodes.LeaveBalanceShort,
                request.Id);
        }
    }

    private async Task EnsureFitsLedgerAsync(
        int employeeId, EmploymentPeriod period, LeaveAdjustment adjustment, CancellationToken cancellationToken)
    {
        var date = adjustment.Date!.Value;
        var opened = await FindOpeningAsync(employeeId, period, cancellationToken);
        if (adjustment.Kind == LeaveMovementKind.Adjustment)
        {
            // Açılış gününe yazılabilir: son çalışma gününde ya da bugün yapılan yanlış açılış başka türlü düzelmezdi.
            if (date < opened)
            {
                throw Invalid(MovementDate, $"Düzeltme, açılış gününden ({opened:dd.MM.yyyy}) önce olamaz.");
            }

            return;
        }

        if (opened is not null)
        {
            throw new ConflictException($"Bu dönemin açılış bakiyesi {opened:dd.MM.yyyy} günüyle girilmiş. Farkı düzeltme olarak yazın.");
        }

        var usedBefore = await Active(employeeId)
            .AnyAsync(r => r.IsAnnual && r.StartDate >= period.Start && r.StartDate <= date, cancellationToken);
        if (usedBefore || await Manual(employeeId, period).AnyAsync(m => m.Date <= date, cancellationToken))
        {
            throw Invalid(
                MovementDate, "Bu günde ya da öncesinde yıllık izin ya da düzeltme var. Açılışı ondan önceki bir güne yazın.");
        }
    }

    private Task<DateOnly?> FindOpeningAsync(int employeeId, EmploymentPeriod period, CancellationToken cancellationToken) =>
        Manual(employeeId, period)
            .Where(m => m.Kind == LeaveMovementKind.Opening)
            .Select(m => (DateOnly?)m.Date)
            .FirstOrDefaultAsync(cancellationToken);

    private IQueryable<LeaveMovement> Manual(int employeeId, EmploymentPeriod period) => db.Set<LeaveMovement>()
        .Where(m => m.EmployeeId == employeeId && m.LeaveRequestId == null
            && m.Date >= period.Start && (period.End == null || m.Date <= period.End));

    private IQueryable<LeaveRequest> Active(int employeeId) => db.Set<LeaveRequest>()
        .Where(r => r.EmployeeId == employeeId
            && (r.Status == LeaveRequestStatus.Pending || r.Status == LeaveRequestStatus.Approved));

    /// <summary>Bu gönderim daha önce kaydedilmişse onun talebi, kaydedilmemişse <c>null</c>.</summary>
    private async Task<LeaveRequest?> FindSubmittedAsync(
        int employeeId, Guid requestId, LeaveDetails leave, CancellationToken cancellationToken)
    {
        // Bütün firmada aranır: numara firmada tektir, başka bir personele gelen aynı gönderim de tanınmalı.
        var request = await db.Set<LeaveRequest>().AsNoTracking()
            .FirstOrDefaultAsync(r => r.CreationRequestId == requestId, cancellationToken);
        return request is null || (request.EmployeeId == employeeId && mapper.ReadDetails(request) == leave)
            ? request
            : throw AlreadySubmitted(request.Id);
    }

    private async Task<bool> IsSubmittedAsync(
        int employeeId, Guid requestId, LeaveAdjustment adjustment, CancellationToken cancellationToken)
    {
        var movement = await db.Set<LeaveMovement>().AsNoTracking()
            .FirstOrDefaultAsync(m => m.CreationRequestId == requestId, cancellationToken);
        if (movement is null)
        {
            return false;
        }

        return movement.EmployeeId == employeeId && mapper.ReadAdjustment(movement) == adjustment
            ? true
            : throw AlreadySubmitted(movement.Id);
    }

    private static ConflictException AlreadySubmitted(int id) => new(
        "Bu form daha önce kaydedildi. Son değişiklikleriniz kaydedilmedi, var olan kayda bakın.",
        ErrorCodes.AlreadySubmitted,
        id);

    private static ValidationException Invalid(string field, string message) => new([new ValidationFailure(field, message)]);
}
