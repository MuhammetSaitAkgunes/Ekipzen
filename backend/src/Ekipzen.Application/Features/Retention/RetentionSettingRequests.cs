using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Documents;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Retention;

/// <summary>Firmanın saklama süresi, geçmişi ve yasal alt sınırlar.</summary>
public sealed record GetRetentionSettingQuery : IRequest<RetentionSettingDto>;

/// <param name="Years">İşten ayrılıştan sonra geçecek yıl.</param>
/// <param name="SeenId">Ekranda görülen <see cref="RetentionSettingDto.CurrentId"/>.</param>
public sealed record SaveRetentionSettingCommand(int Years, int? SeenId) : IRequest<RetentionSettingDto>;

/// <param name="CurrentId">Geçerli seçimin numarası; firma hiç seçmediyse boştur.</param>
/// <param name="History">En yenisi önce.</param>
/// <param name="Minimums">Bugün yürürlükteki yasal alt sınırlar; firmanın süresi daha kısaysa bunlar geçerlidir.</param>
public sealed record RetentionSettingDto(
    int Years, int? CurrentId, IReadOnlyList<RetentionChangeDto> History, IReadOnlyList<RetentionMinimumDto> Minimums);

public sealed record RetentionChangeDto(int Years, DateTime SetAtUtc, string SetByName)
{
    public override string ToString() => nameof(RetentionChangeDto);
}

public sealed record RetentionMinimumDto(
    int Years, RetentionStart Start, DateOnly CheckedOn, IReadOnlyList<string> Types, IReadOnlyList<RetentionSourceDto> Sources);

public sealed record RetentionSourceDto(string Title, DateOnly PublishedOn, string Url);

public interface IRetentionSettings
{
    Task<RetentionSettingDto> ReadAsync(CancellationToken cancellationToken);

    /// <summary>Aynı seçim yinelenirse ikinci satır yazılmaz.</summary>
    /// <exception cref="ConflictException">Süre bu arada başkası tarafından değiştirilmiş.</exception>
    Task SaveAsync(int years, int? seenId, CancellationToken cancellationToken);
}

public sealed class SaveRetentionSettingCommandValidator : AbstractValidator<SaveRetentionSettingCommand>
{
    public SaveRetentionSettingCommandValidator() =>
        RuleFor(x => x.Years).InclusiveBetween(RetentionSetting.MinYears, RetentionSetting.MaxYears)
            .WithMessage($"Saklama süresi {RetentionSetting.MinYears} ile {RetentionSetting.MaxYears} yıl arasında olmalı.");
}

public sealed class RetentionSettingHandler(IRetentionSettings settings, ICurrentAccess access) :
    IRequestHandler<GetRetentionSettingQuery, RetentionSettingDto>,
    IRequestHandler<SaveRetentionSettingCommand, RetentionSettingDto>
{
    public Task<RetentionSettingDto> Handle(GetRetentionSettingQuery request, CancellationToken cancellationToken)
    {
        access.RequireCompanyAdmin();
        return settings.ReadAsync(cancellationToken);
    }

    public async Task<RetentionSettingDto> Handle(SaveRetentionSettingCommand request, CancellationToken cancellationToken)
    {
        access.RequireCompanyAdmin();
        await settings.SaveAsync(request.Years, request.SeenId, cancellationToken);
        return await settings.ReadAsync(cancellationToken);
    }
}
