using Ekipzen.Domain.Garnishments;

namespace Ekipzen.Domain.Payroll;

/// <summary>
/// Net ücretten icra kesintileri. Süren nafaka bütün olarak ve önce kesilir; kalan net üzerinden öteki dosyalar sıraya
/// girer ve öndeki bitmeden sonrakine geçilmez (İcra ve İflas Kanunu m. 83; Yargıtay 12. HD). Öndeki bu ay biterse
/// sonraki, kendi payından o ay kesilmiş olan kadar eksik alır: iki dosya aynı ay üst üste binmez.
/// </summary>
internal static class GarnishmentDeductions
{
    /// <summary>Ayın bordrosuna giren dosyalar; kapananlar ve aydan sonra tebliğ edilenler girmez.</summary>
    public static IEnumerable<GarnishmentClaim> ClaimsOf(PayrollInput input)
    {
        var nextMonth = input.Month.AddMonths(1);
        return input.Garnishments.Where(claim => claim.Status != GarnishmentStatus.Closed && claim.ServedOn < nextMonth);
    }

    public static IReadOnlyList<GarnishmentLine> From(decimal netPay, PayrollInput input)
    {
        var claims = ClaimsOf(input).OrderBy(claim => claim.SortOrder ?? int.MaxValue).ToList();
        var alimony = CurrentAlimony(netPay, claims);
        var queue = new Queue(netPay - alimony.Values.Sum());
        return [.. claims.Select(claim => queue.Next(claim, alimony.GetValueOrDefault(claim)))];
    }

    private static Dictionary<GarnishmentClaim, decimal> CurrentAlimony(
        decimal netPay,
        IReadOnlyList<GarnishmentClaim> claims)
    {
        var amounts = new Dictionary<GarnishmentClaim, decimal>(ReferenceEqualityComparer.Instance);
        var left = netPay;
        foreach (var claim in claims.Where(claim => claim is { Type: DeductionType.Alimony, Status: GarnishmentStatus.Open }))
        {
            var amount = Math.Min(claim.MonthlyAmount ?? 0m, left);
            amounts.Add(claim, amount);
            left -= amount;
        }

        return amounts;
    }

    private sealed class Queue(decimal seizableNet)
    {
        private decimal _taken;
        private bool _occupied;

        public GarnishmentLine Next(GarnishmentClaim claim, decimal alimony)
        {
            if (claim.Status == GarnishmentStatus.Suspended)
            {
                return new GarnishmentLine(claim.GarnishmentId, GarnishmentLineState.Suspended, 0m, 0m);
            }

            var share = Share(claim);
            if (share is null)
            {
                return new GarnishmentLine(claim.GarnishmentId, GarnishmentLineState.Deducted, alimony, 0m);
            }

            var debtLeft = claim.DebtAmount - claim.PaidTowardDebt;
            var state = StateOf(debtLeft);
            var amount = state == GarnishmentLineState.Deducted ? Take(share.Value, debtLeft) : 0m;
            return new GarnishmentLine(
                claim.GarnishmentId,
                alimony > 0m ? GarnishmentLineState.Deducted : state,
                alimony,
                amount);
        }

        /// <summary>Dosyanın sıradaki payı; boşsa sıraya girmez (yalnız süren nafaka).</summary>
        private decimal? Share(GarnishmentClaim claim)
        {
            if (claim.HasRate)
            {
                return Kurus.Round(seizableNet * claim.RateNumerator!.Value / claim.RateDenominator!.Value);
            }

            return claim.Type == DeductionType.Alimony ? null : claim.MonthlyAmount;
        }

        private GarnishmentLineState StateOf(decimal? debtLeft)
        {
            if (debtLeft <= 0m)
            {
                return GarnishmentLineState.PaidOff;
            }

            return _occupied ? GarnishmentLineState.Waiting : GarnishmentLineState.Deducted;
        }

        private decimal Take(decimal share, decimal? debtLeft)
        {
            var room = Math.Max(Math.Min(share, seizableNet) - _taken, 0m);
            var amount = Math.Min(room, debtLeft ?? room);
            _taken += amount;
            _occupied = debtLeft is null || amount < debtLeft;
            return amount;
        }
    }
}
