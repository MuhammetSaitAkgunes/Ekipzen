using Ekipzen.Application.Common;
using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Domain.PayrollFiles;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Platform;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.PayrollFiles;

public sealed class PayrollFileLog(
    TenantDbContext db, PlatformDbContext platform, PayrollFileFormats formats, ICurrentUser user, ICurrentAccess access,
    TimeProvider clock) : IPayrollFileLog
{
    public async Task RecordAsync(
        PayrollFileKind kind, IPayrollFileFormat format, TimesheetMonth month, int rowCount, CancellationToken cancellationToken)
    {
        var userId = user.RequiredUserId;
        var account = await platform.Users.Where(u => u.Id == userId)
            .Select(u => new { u.DisplayName, Email = u.Email! })
            .SingleAsync(cancellationToken);
        db.Add(new PayrollFileDownload
        {
            Kind = kind,
            Format = format.Code,
            Month = month.First,
            RowCount = rowCount,
            DownloadedAtUtc = clock.GetUtcNow().UtcDateTime,
            DownloadedByUserId = userId,
            DownloadedByRole = access.Role,
            DownloadedByName = account.DisplayName,
            DownloadedByEmail = account.Email.ToLowerInvariant(),
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<PayrollFileDownloadDto>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var downloads = db.Set<PayrollFileDownload>().AsNoTracking();
        var total = await downloads.CountAsync(cancellationToken);
        var items = await downloads.OrderByDescending(d => d.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<PayrollFileDownloadDto>(
            items.ConvertAll(d => new PayrollFileDownloadDto(
                d.Id, DateTime.SpecifyKind(d.DownloadedAtUtc, DateTimeKind.Utc), d.DownloadedByRole, d.DownloadedByName,
                d.DownloadedByEmail, d.Kind, formats.NameOf(d.Format), d.Month, d.RowCount)),
            total, page, pageSize);
    }
}
