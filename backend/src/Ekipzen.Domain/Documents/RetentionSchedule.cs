namespace Ekipzen.Domain.Documents;

/// <summary>
/// Bir belgenin ne zamana kadar saklanacağı: firmanın süresi ile türün yasal alt sınırından uzun olanı. Süre kişi işten
/// ayrılınca başlar; çalışanın belgesi için sorulmaz.
/// </summary>
/// <remarks>
/// Belge bir çalışma dönemine bağlı değildir. Yeniden işe alınanın bütün belgelerinde süre en son ayrılıştan sayılır.
/// </remarks>
public sealed partial class RetentionSchedule
{
    /// <param name="minimums">Bir tür için birden çok satır varsa o gün yürürlükte olan en yenisi geçerlidir.</param>
    public RetentionSchedule(IReadOnlyList<RetentionMinimum> minimums)
    {
        if (minimums.SelectMany(m => m.Types.Select(type => (type, m.From))).GroupBy(row => row).Any(same => same.Count() > 1))
        {
            throw new ArgumentException("Aynı türün aynı günde başlayan iki alt sınırı olamaz.", nameof(minimums));
        }

        Minimums = minimums;
    }

    public IReadOnlyList<RetentionMinimum> Minimums { get; }

    /// <summary>Türün o gün yürürlükteki yasal alt sınırı; bilinen bir sınır yoksa <c>null</c>.</summary>
    public RetentionMinimum? MinimumFor(string typeCode, DateOnly today) =>
        Minimums.Where(m => m.From <= today && m.Types.Contains(typeCode)).MaxBy(m => m.From);

    /// <summary>Belgenin saklanması gereken son gün; ertesi gün silinebilir.</summary>
    public DateOnly KeptUntil(string typeCode, DateOnly leftOn, int companyYears, DateOnly today)
    {
        var company = leftOn.AddYears(companyYears);
        return MinimumFor(typeCode, today)?.KeptUntil(leftOn) is { } law && law > company ? law : company;
    }

    public bool IsOver(string typeCode, DateOnly leftOn, int companyYears, DateOnly today) =>
        KeptUntil(typeCode, leftOn, companyYears, today) < today;
}
