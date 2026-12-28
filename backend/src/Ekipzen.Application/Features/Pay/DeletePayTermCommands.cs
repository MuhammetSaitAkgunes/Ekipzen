using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Pay;

/// <summary>Yanlış ayla girilen kuralı siler. O ayların hesabı bir önceki kurala döner.</summary>
/// <param name="EmployeeId">Boşsa firmanın kuralı.</param>
/// <param name="EffectiveFrom">Kuralın ayı.</param>
/// <param name="Version">Kuralın okunduğu andaki sürümü: başkasının az önce düzelttiği kural sorulmadan silinmesin.</param>
public sealed record DeletePayRuleCommand(int? EmployeeId, DateOnly EffectiveFrom, byte[] Version) : IRequest;

/// <summary>Yanlış ayla girilen ücreti siler.</summary>
/// <param name="EmployeeId">Ücretin sahibi.</param>
/// <param name="EffectiveFrom">Ücretin ayı.</param>
/// <param name="Version">Ücretin okunduğu andaki sürümü.</param>
public sealed record DeleteWageCommand(int EmployeeId, DateOnly EffectiveFrom, byte[] Version) : IRequest;

public sealed class DeletePayRuleCommandValidator : AbstractValidator<DeletePayRuleCommand>
{
    public DeletePayRuleCommandValidator() => RuleFor(x => x.Version).NotEmpty();
}

public sealed class DeleteWageCommandValidator : AbstractValidator<DeleteWageCommand>
{
    public DeleteWageCommandValidator() => RuleFor(x => x.Version).NotEmpty();
}

public sealed class DeletePayTermCommandHandler(IPayRuleStore rules, IWageStore wages) :
    IRequestHandler<DeletePayRuleCommand>,
    IRequestHandler<DeleteWageCommand>
{
    public Task Handle(DeletePayRuleCommand request, CancellationToken cancellationToken) =>
        rules.DeleteAsync(request.EmployeeId, request.EffectiveFrom, request.Version, cancellationToken);

    public Task Handle(DeleteWageCommand request, CancellationToken cancellationToken) =>
        wages.DeleteAsync(request.EmployeeId, request.EffectiveFrom, request.Version, cancellationToken);
}
