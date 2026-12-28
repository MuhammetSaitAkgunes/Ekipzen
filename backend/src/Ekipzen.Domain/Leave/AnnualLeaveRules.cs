namespace Ekipzen.Domain.Leave;

/// <summary>
/// Tamamlanan her hizmet yılının kazandırdığı en az yıllık izin. Kanun değişince eski satır durur, yenisi
/// geçerli olduğu günle eklenir.
/// </summary>
/// <remarks>
/// Kaynak: 4857 sayılı İş Kanunu md. 53 (mevzuat.gov.tr, okundu: 28.12.2026). Yer altı işlerinin dört günlük
/// eki ve sözleşmenin verdiği fazlası burada yoktur, düzeltme hareketiyle girilir.
/// </remarks>
public static class AnnualLeaveRules
{
    private static readonly RuleSet[] Rules =
    [
        new(new(2003, 6, 10), Tiers: [(1, 14), (6, 20), (15, 26)], YoungestFullAge: 19, OldestStandardAge: 49, ProtectedAgeDays: 20),
    ];

    /// <summary>Bundan önce kazanılan izin eski kanuna bağlıdır; hesaplanmaz, açılış bakiyesiyle girilir.</summary>
    public static DateOnly EffectiveFrom => Rules[0].EffectiveFrom;

    /// <param name="earnedOn">Hizmet yılının tamamlandığı gün. <see cref="EffectiveFrom"/> gününden önce olamaz.</param>
    /// <param name="serviceYears">O gün tamamlanan toplam hizmet yılı, en az bir.</param>
    /// <param name="birthDate">Bilinmiyorsa yaşa bağlı alt sınır uygulanmaz.</param>
    public static int DaysFor(DateOnly earnedOn, int serviceYears, DateOnly? birthDate)
    {
        var rule = Rules.Last(r => r.EffectiveFrom <= earnedOn);
        var days = rule.Tiers.Last(t => t.FromYear <= serviceYears).Days;
        return birthDate is { } birth && rule.ProtectsAge(AgeOn(earnedOn, birth))
            ? Math.Max(days, rule.ProtectedAgeDays)
            : days;
    }

    private static int AgeOn(DateOnly date, DateOnly birth)
    {
        var age = date.Year - birth.Year;
        return birth.AddYears(age) > date ? age - 1 : age;
    }

    private sealed record RuleSet(
        DateOnly EffectiveFrom, (int FromYear, int Days)[] Tiers, int YoungestFullAge, int OldestStandardAge, int ProtectedAgeDays)
    {
        /// <summary>On sekiz ve daha küçük, elli ve daha büyük yaştakiler.</summary>
        public bool ProtectsAge(int age) => age < YoungestFullAge || age > OldestStandardAge;
    }
}
