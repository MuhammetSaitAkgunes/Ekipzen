using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Application.Features.Closing;
using Ekipzen.Application.Features.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Self;

/// <param name="Month">Ayın ilk günü.</param>
public sealed record MyPayslipMonthDto(DateOnly Month, DateTime ApprovedAtUtc);

/// <summary>
/// Çalışanın kendi bordrosu. İcra dosyasının ayrıntısı, müşavirin programıyla karşılaştırma, işverenin maliyeti, engellilik ve
/// firmaya yazılan uyarılar burada yoktur; yeni bir alan ancak buraya yazılırsa çalışana görünür.
/// </summary>
/// <param name="AppliesMinimumWageExemption">Asgari ücretin vergi istisnası bu işyerinde uygulandı mı.</param>
/// <param name="GarnishmentTotal">İcra ve nafaka toplamı; hangi dosyaya kesildiği yazmaz.</param>
/// <param name="AmountPayable">Eline geçen.</param>
public sealed record MyPayslipDto(
    DateOnly Month, DateTime ApprovedAtUtc, int PremiumDays, IReadOnlyList<EarningDto> Earnings, decimal GrossPay, decimal PremiumBase,
    decimal EmployeePremium, decimal EmployeeUnemployment, decimal TaxBase, decimal CumulativeTaxBase, bool AppliesMinimumWageExemption,
    decimal IncomeTaxExemption, decimal IncomeTax, decimal StampTax, decimal NetPay, decimal GarnishmentTotal, decimal OtherDeductions, decimal AmountPayable)
{
    public override string ToString() => nameof(MyPayslipDto);

    public static MyPayslipDto From(Payslip payslip, DateTime approvedAtUtc)
    {
        var (input, statement) = (payslip.Input!, payslip.Statement!);
        return new MyPayslipDto(
            payslip.Month, approvedAtUtc, input.PremiumDays, statement.ListEarnings(), statement.GrossPay, statement.PremiumBase,
            statement.EmployeePremium, statement.EmployeeUnemployment, statement.TaxBase, statement.CumulativeTaxBase,
            input.AppliesMinimumWageExemption, statement.IncomeTaxExemption, statement.IncomeTax, statement.StampTax, statement.NetPay, statement.GarnishmentTotal,
            statement.OtherDeductions, statement.AmountPayable);
    }
}

public sealed record ListMyPayslipsQuery : IRequest<IReadOnlyList<MyPayslipMonthDto>>;

public sealed record GetMyPayslipQuery(DateOnly Month) : IRequest<MyPayslipDto>;

/// <summary>Yalnız yürürlükteki onaylı bordrolar. Onay düşünce ya da ay geri açılınca kayıt burada yoktur.</summary>
public interface IMyPayslipReader
{
    /// <returns>En yenisi önce.</returns>
    Task<IReadOnlyList<MyPayslipMonthDto>> ListAsync(int employeeId, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">O ay onaylı bir bordrosu yok; hesaplanmış ama onaylanmamış olduğu söylenmez.</exception>
    Task<MyPayslipDto> FindAsync(int employeeId, DateOnly month, CancellationToken cancellationToken);
}

public sealed class GetMyPayslipQueryValidator : AbstractValidator<GetMyPayslipQuery>
{
    public GetMyPayslipQueryValidator() => RuleFor(x => x.Month).MustBeTimesheetMonth();
}

public sealed class MyPayslipsHandler(IMyPayslipReader payslips, ICurrentEmployee me) :
    IRequestHandler<ListMyPayslipsQuery, IReadOnlyList<MyPayslipMonthDto>>,
    IRequestHandler<GetMyPayslipQuery, MyPayslipDto>
{
    public Task<IReadOnlyList<MyPayslipMonthDto>> Handle(ListMyPayslipsQuery request, CancellationToken cancellationToken) =>
        payslips.ListAsync(me.Id, cancellationToken);

    public Task<MyPayslipDto> Handle(GetMyPayslipQuery request, CancellationToken cancellationToken) =>
        payslips.FindAsync(me.Id, request.Month, cancellationToken);
}
