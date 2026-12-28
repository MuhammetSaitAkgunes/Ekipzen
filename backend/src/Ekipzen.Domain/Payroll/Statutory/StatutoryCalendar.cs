namespace Ekipzen.Domain.Payroll.Statutory;

/// <summary>Bordronun okuduğu kanuni tutarların tek yeri. Hesap kodu hiçbir oranı kendisi yazmaz.</summary>
public sealed partial class StatutoryCalendar(IReadOnlyList<StatutoryPeriod> periods)
{
    public IReadOnlyList<StatutoryPeriod> Periods { get; } = periods;

    /// <summary>Ayın dönemi, kesinleşmemiş olsa da. Hiçbir dönem kapsamıyorsa boş; en yakın dönem kullanılmaz.</summary>
    public StatutoryPeriod? Find(DateOnly month) => Periods.SingleOrDefault(period => period.Covers(month));
}
