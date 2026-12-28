using Ekipzen.Application.Common;
using Ekipzen.Domain.Garnishments;
using FluentValidation;

namespace Ekipzen.Application.Features.Garnishments;

/// <remarks>
/// Mesajlar girilen değeri yinelemez. Oranın mevzuata uygunluğu denetlenmez: sınır alacağın türüne göre
/// değişir ve belirleyici olan gelen yazıdır.
/// </remarks>
public sealed class GarnishmentCardValidator : AbstractValidator<GarnishmentCard>
{
    public const decimal MaximumAmount = 999_999_999.99m;

    private const string AmountMessage = "Tutar sıfırdan büyük ve en çok iki ondalıklı olmalı.";

    private const string AlimonyMessage =
        "Nafakada oran ile borç birlikte yazılır. Süren nafakaya yalnız aylık tutarı, birikmiş nafakaya borcu ve oranı yazın.";

    private static readonly DateOnly Earliest = new(1990, 1, 1);

    public GarnishmentCardValidator(TimeProvider clock)
    {
        LetterRules(clock);
        DeductionRules();
        StatusRules(clock);
    }

    private void LetterRules(TimeProvider clock)
    {
        RuleFor(x => x.Office).NotEmpty().MaximumLength(200).MustBeReadable().WithName("İcra dairesi ya da kurum");
        RuleFor(x => x.FileNumber).NotEmpty().MaximumLength(50).MustBeReadable().WithName("Dosya no");
        RuleFor(x => x.Creditor).MaximumLength(200).MustBeReadable().WithName("Alacaklı");
        RuleFor(x => x.ServedOn)
            .NotNull().WithMessage("Tebliğ tarihi yazılmalı.")
            .Must(date => date is null || (date >= Earliest && date <= clock.TodayInTurkey()))
            .WithMessage("Tebliğ tarihi geçersiz ya da ileride.");
    }

    private void DeductionRules()
    {
        RuleFor(x => x.DeductionType)
            .NotNull().WithMessage("Kesinti türü seçilmeli.")
            .IsInEnum().WithMessage("Kesinti türü geçersiz.");
        RuleFor(x => x.DebtAmount)
            .Must(IsAmount).WithMessage(AmountMessage)
            .Must((card, amount) => amount is not null || card.Rate is null || !IsOpenAlimony(card))
            .WithMessage(AlimonyMessage)
            .Must((card, amount) => amount is not null || card.DeductionType is null or DeductionType.Alimony)
            .WithMessage("Borç tutarı yazılmalı. Yalnız nafakada boş kalabilir.");
        RuleFor(x => x.Rate)
            .Must(rate => rate is null || DeductionRate.Parse(rate) is not null)
            .WithMessage("Oranı 1/4 ya da %25 biçiminde yazın.")
            .Must((card, rate) => rate is not null || card.MonthlyAmount is not null)
            .WithMessage("Kesinti oranını, aylık sabit tutarı ya da ikisini birden yazın.")
            .Must((card, rate) => rate is not null || card.MonthlyAmount is null || card.DebtAmount is null || !IsOpenAlimony(card))
            .WithMessage(AlimonyMessage);
        RuleFor(x => x.MonthlyAmount).Must(IsAmount).WithMessage(AmountMessage);
    }

    private void StatusRules(TimeProvider clock)
    {
        RuleFor(x => x.Status)
            .NotNull().WithMessage("Durum seçilmeli.")
            .IsInEnum().WithMessage("Durum geçersiz.");
        RuleFor(x => x.ClosedOn)
            .Must((card, date) => (date is not null) == (card.Status == GarnishmentStatus.Closed))
            .WithMessage("Kapanış tarihi, durumu Kapandı olan dosyada yazılır.")
            .Must((card, date) => date is null || card.ServedOn is null || date >= card.ServedOn)
            .WithMessage("Kapanış tarihi tebliğ tarihinden önce olamaz.")
            .Must(date => date is null || date <= clock.TodayInTurkey())
            .WithMessage("Kapanış tarihi ileride olamaz.");
    }

    /// <summary>
    /// Bordronun hesaplayamadığı yazım kayıtta söylenir. Bordro kapanan ve durdurulan dosyaya bakmaz; onlarda sorulmaz ki
    /// eski bir kayıt kapatılabilsin.
    /// </summary>
    private static bool IsOpenAlimony(GarnishmentCard card) =>
        card is { DeductionType: DeductionType.Alimony, Status: GarnishmentStatus.Open };

    /// <summary>Kuruştan küçüğü reddedilir; veritabanı onu sessizce yuvarlardı.</summary>
    private static bool IsAmount(decimal? amount) =>
        amount is null || (amount > 0 && amount <= MaximumAmount && decimal.Round(amount.Value, 2) == amount);
}
