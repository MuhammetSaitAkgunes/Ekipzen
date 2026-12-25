using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Garnishments;

/// <summary>
/// Kapanmamış dosyaların kesinti sırası. Tek tek sıra numarası yazılsaydı iki dosya aynı numarayı
/// alabilirdi; bütün sıra tek istekte verildiği için çakışma oluşamaz.
/// </summary>
/// <param name="EmployeeId">Dosyaların sahibi.</param>
/// <param name="Seen">Kişinin ekranda gördüğü sıra; arada değiştiyse istek reddedilir.</param>
/// <param name="Wanted">Aynı dosyalar, istenen sırayla.</param>
public sealed record ReorderGarnishmentsCommand(int EmployeeId, IReadOnlyList<int> Seen, IReadOnlyList<int> Wanted)
    : IRequest<IReadOnlyList<GarnishmentDto>>;

public sealed class ReorderGarnishmentsCommandValidator : AbstractValidator<ReorderGarnishmentsCommand>
{
    public ReorderGarnishmentsCommandValidator()
    {
        RuleFor(x => x.Seen).NotEmpty();
        RuleFor(x => x.Wanted)
            .Must((command, wanted) => command.Seen is not null && wanted is not null
                && wanted.Order().SequenceEqual(command.Seen.Order()))
            .WithMessage("İstenen sıra, görünen dosyaların hepsini birer kez içermeli.");
    }
}

public sealed class ReorderGarnishmentsCommandHandler(IGarnishmentStore garnishments)
    : IRequestHandler<ReorderGarnishmentsCommand, IReadOnlyList<GarnishmentDto>>
{
    public Task<IReadOnlyList<GarnishmentDto>> Handle(
        ReorderGarnishmentsCommand request, CancellationToken cancellationToken) =>
        garnishments.ReorderAsync(request.EmployeeId, request.Seen, request.Wanted, cancellationToken);
}
