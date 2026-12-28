using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Self;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Infrastructure.Payroll;
using Ekipzen.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace Ekipzen.Infrastructure.Self;

/// <remarks>Taslağı hesaplayan koda hiç uğramaz: onaylanmamış bir tutar buradan yanlışlıkla da çıkamaz.</remarks>
public sealed class MyPayslipReader(TenantDbContext db, PayrollRecordMapper mapper) : IMyPayslipReader
{
    public async Task<IReadOnlyList<MyPayslipMonthDto>> ListAsync(int employeeId, CancellationToken cancellationToken) =>
        (await Visible(employeeId).OrderByDescending(p => p.Payroll!.Month)
            .Select(p => new { p.Payroll!.Month, p.Payroll.ApprovedAtUtc }).ToListAsync(cancellationToken))
        .ConvertAll(p => new MyPayslipMonthDto(p.Month, Utc(p.ApprovedAtUtc)));

    public async Task<MyPayslipDto> FindAsync(int employeeId, DateOnly month, CancellationToken cancellationToken)
    {
        var found = await Visible(employeeId).Where(p => p.Payroll!.Month == month)
            .Select(p => new { Row = p, p.Payroll!.ApprovedAtUtc }).FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Bu ayın bordrosu yok.");
        return MyPayslipDto.From(mapper.Read(found.Row, month), Utc(found.ApprovedAtUtc));
    }

    private IQueryable<ApprovedPayslip> Visible(int employeeId) =>
        db.Set<ApprovedPayslip>().AsNoTracking().InForce().Where(p => p.EmployeeId == employeeId && p.IsCalculated);

    private static DateTime Utc(DateTime time) => DateTime.SpecifyKind(time, DateTimeKind.Utc);
}
