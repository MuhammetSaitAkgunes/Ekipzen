using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Platform;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Reminders;

/// <summary>Müşavirin seçimleri, firmaları ve son hatırlatmalar.</summary>
public sealed record GetReminderSettingsQuery : IRequest<ReminderSettingsDto>;

/// <summary>Bir türü müşavirin bütün firmalarında açar ya da kapatır.</summary>
public sealed record SetReminderCommand(ReminderCategories Category, bool IsOn) : IRequest;

/// <summary>Bir türü yalnız seçili firmada açar ya da kapatır.</summary>
public sealed record SetCompanyReminderCommand(ReminderCategories Category, bool IsOn) : IRequest;

/// <param name="Muted">Bütün firmalarda kapalı olanlar.</param>
/// <param name="Companies">Kişinin müşaviri olduğu firmalar, ada göre.</param>
/// <param name="HistoryDays">Geçmişin kaç günü kapsadığı.</param>
/// <param name="History">Giden hatırlatmalar, yeniden eskiye.</param>
public sealed record ReminderSettingsDto(
    IReadOnlyList<ReminderCategories> Muted, IReadOnlyList<ReminderCompanyChoicesDto> Companies, int HistoryDays,
    IReadOnlyList<ReminderHistoryDto> History);

/// <param name="Available">Firma şu an okunamıyorsa <c>false</c>; elle yapılmış hatırlatmaları geçmişte eksiktir.</param>
/// <param name="HasRecipient">Girişini yapmış firma yetkilisi var. Yoksa açık türler de firmaya gitmez.</param>
/// <param name="Muted">Kişinin yalnız bu firmada kapattıkları.</param>
/// <param name="MutedByOthers">Firmanın öteki müşavirlerinin kapattıkları; bunlar firmaya gitmez.</param>
public sealed record ReminderCompanyChoicesDto(
    int Id, string Name, bool Available, bool HasRecipient, IReadOnlyList<ReminderCategories> Muted,
    IReadOnlyList<MutedByOtherDto> MutedByOthers);

public sealed record MutedByOtherDto(ReminderCategories Category, string AdvisorName);

/// <param name="Categories">Kendiliğinden gidende neyin hatırlatıldığı; elle yapılanda boştur, o hepsini yazar.</param>
/// <param name="IsToCompany">Firmaya gitti. Değilse kişinin kendisine.</param>
public sealed record ReminderHistoryDto(
    int CompanyId, string CompanyName, IReadOnlyList<ReminderCategories> Categories, bool IsToCompany, ReminderDto Reminder);

/// <summary>Müşavirlerin seçimleri ve kendiliğinden gidenlerin kaydı. Firma veritabanına bakmaz.</summary>
public interface IAutomaticReminders
{
    Task<ReminderChoices> ReadChoicesAsync(string userId, IReadOnlyCollection<int> companyIds, CancellationToken cancellationToken);

    /// <param name="userId">Seçen müşavir.</param>
    /// <param name="companyId">Boşsa bütün firmaları.</param>
    /// <param name="category">Tek bir tür.</param>
    /// <param name="isOn">Zaten öyleyse bir şey değişmez.</param>
    /// <param name="cancellationToken">İstek bırakılınca iptal olur.</param>
    Task ChooseAsync(string userId, int? companyId, ReminderCategories category, bool isOn, CancellationToken cancellationToken);

    /// <summary>Firmalara ve <paramref name="userId"/> kişisine gidenler. Firmanın birkaç yetkilisine aynı gün giden tek kayıttır.</summary>
    Task<IReadOnlyList<AutomaticReminder>> ListAsync(
        string userId, IReadOnlyCollection<int> companyIds, DateOnly since, CancellationToken cancellationToken);
}

/// <param name="Everywhere">Kişinin bütün firmalarında kapattıkları.</param>
/// <param name="ByCompany">Kişinin tek firmada kapattıkları.</param>
/// <param name="ByOthers">Firmaların öteki müşavirlerinin kapattıkları.</param>
/// <param name="Reachable">Girişini yapmış yetkilisi olan firmalar.</param>
public sealed record ReminderChoices(
    IReadOnlyList<ReminderCategories> Everywhere,
    ILookup<int, ReminderCategories> ByCompany,
    ILookup<int, MutedByOtherDto> ByOthers,
    IReadOnlySet<int> Reachable);

public sealed record AutomaticReminder(int CompanyId, bool IsToCompany, IReadOnlyList<ReminderCategories> Categories, ReminderDto Reminder);

public sealed class SetReminderCommandValidator : AbstractValidator<SetReminderCommand>
{
    public SetReminderCommandValidator() => RuleFor(x => x.Category).IsSingleCategory();
}

public sealed class SetCompanyReminderCommandValidator : AbstractValidator<SetCompanyReminderCommand>
{
    public SetCompanyReminderCommandValidator() => RuleFor(x => x.Category).IsSingleCategory();
}

public static class ReminderCategoryRules
{
    internal static IRuleBuilderOptions<T, ReminderCategories> IsSingleCategory<T>(this IRuleBuilder<T, ReminderCategories> rule) =>
        rule.Must(category => category.Split() is [var only] && only == category).WithMessage("Hatırlatma türü okunamadı.");

    /// <summary>Birlikte giden türler, tek tek.</summary>
    public static IReadOnlyList<ReminderCategories> Split(this ReminderCategories categories) =>
        [.. Enum.GetValues<ReminderCategories>().Where(c => c != ReminderCategories.None && categories.HasFlag(c))];
}

/// <remarks>Seçen müşavirdir. Firma yetkilisi kendine gelen hatırlatmayı kapatamaz, müşavirinden ister.</remarks>
public sealed class ReminderSettingsHandler(
    IAccessibleCompanies companies, IAutomaticReminders automatic, ICurrentUser user, ICurrentAccess access, ICurrentTenant tenant,
    TimeProvider clock) :
    IRequestHandler<GetReminderSettingsQuery, ReminderSettingsDto>,
    IRequestHandler<SetReminderCommand>,
    IRequestHandler<SetCompanyReminderCommand>
{
    private const int HistoryDays = 30;

    public async Task<ReminderSettingsDto> Handle(GetReminderSettingsQuery request, CancellationToken cancellationToken)
    {
        var since = clock.TodayInTurkey().AddDays(-HistoryDays);
        var readings = (await companies.ReadAsync<ICompanyReminders, IReadOnlyList<ReminderDto>>(
                (reminders, limit) => reminders.ListAsync(since.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), limit), cancellationToken))
            .Where(r => r.Company.Role == AccessRole.Advisor).ToList();
        var names = readings.ToDictionary(r => r.Company.Id, r => r.Company.Name);
        var choices = await automatic.ReadChoicesAsync(user.RequiredUserId, names.Keys, cancellationToken);
        var sent = await automatic.ListAsync(user.RequiredUserId, names.Keys, since, cancellationToken);

        return new ReminderSettingsDto(
            choices.Everywhere,
            [.. readings.Select(r => new ReminderCompanyChoicesDto(
                r.Company.Id, r.Company.Name, r.Available, choices.Reachable.Contains(r.Company.Id),
                [.. choices.ByCompany[r.Company.Id]], [.. choices.ByOthers[r.Company.Id]]))],
            HistoryDays,
            [.. readings
                .SelectMany(r => (r.Result ?? []).Select(manual =>
                    new ReminderHistoryDto(r.Company.Id, r.Company.Name, [], IsToCompany: true, manual)))
                .Concat(sent.Select(a => new ReminderHistoryDto(a.CompanyId, names[a.CompanyId], a.Categories, a.IsToCompany, a.Reminder)))
                .OrderByDescending(h => h.Reminder.RemindedAtUtc)
                .ThenBy(h => h.CompanyId)]);
    }

    public async Task Handle(SetReminderCommand request, CancellationToken cancellationToken)
    {
        // Oturumun açık ve iki adımlı girişin kurulu olduğuna da bu okuma bakar.
        var listed = await companies.ListAsync(cancellationToken);
        EnsureAdvisor(listed.Any(c => c.Company.Role == AccessRole.Advisor));
        await automatic.ChooseAsync(user.RequiredUserId, companyId: null, request.Category, request.IsOn, cancellationToken);
    }

    public Task Handle(SetCompanyReminderCommand request, CancellationToken cancellationToken)
    {
        EnsureAdvisor(access.Role == AccessRole.Advisor);
        return automatic.ChooseAsync(user.RequiredUserId, tenant.Id, request.Category, request.IsOn, cancellationToken);
    }

    private static void EnsureAdvisor(bool isAdvisor)
    {
        if (!isAdvisor)
        {
            throw new ForbiddenException("Hatırlatmaları yalnız mali müşavir seçebilir.", ErrorCodes.AdvisorRequired);
        }
    }
}
