using Ekipzen.Application.Features.Garnishments;
using Ekipzen.Domain.Garnishments;

namespace Ekipzen.Infrastructure.Garnishments;

/// <summary>Kart ile satır arasındaki tek eşleme; karta alan eklenince iki yöntem de değişir.</summary>
internal static class GarnishmentCardMapper
{
    /// <param name="card">Doğrulanmış kart.</param>
    /// <param name="garnishment">Yazılacak satır. Sırasını çağıran verir.</param>
    public static void Write(GarnishmentCard card, Garnishment garnishment)
    {
        var rate = DeductionRate.Parse(card.Rate);

        garnishment.Office = card.Office!;
        garnishment.FileNumber = card.FileNumber!;
        garnishment.Creditor = card.Creditor;
        garnishment.DocumentId = card.DocumentId;
        garnishment.ServedOn = card.ServedOn!.Value;
        garnishment.DeductionType = card.DeductionType!.Value;
        garnishment.DebtAmount = card.DebtAmount;
        garnishment.RateNumerator = rate?.Numerator;
        garnishment.RateDenominator = rate?.Denominator;
        garnishment.MonthlyAmount = card.MonthlyAmount;
        garnishment.Status = card.Status!.Value;
        garnishment.ClosedOn = card.ClosedOn;
    }

    public static GarnishmentCard Read(Garnishment garnishment) => new()
    {
        Office = garnishment.Office,
        FileNumber = garnishment.FileNumber,
        Creditor = garnishment.Creditor,
        DocumentId = garnishment.DocumentId,
        ServedOn = garnishment.ServedOn,
        DeductionType = garnishment.DeductionType,
        DebtAmount = garnishment.DebtAmount,
        Rate = garnishment is { RateNumerator: { } top, RateDenominator: { } bottom }
            ? new DeductionRate(top, bottom).ToString()
            : null,
        MonthlyAmount = garnishment.MonthlyAmount,
        Status = garnishment.Status,
        ClosedOn = garnishment.ClosedOn,
    };
}
