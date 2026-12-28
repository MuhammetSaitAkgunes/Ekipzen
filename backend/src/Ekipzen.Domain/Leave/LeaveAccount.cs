namespace Ekipzen.Domain.Leave;

/// <summary>
/// Bir çalışma döneminin yıllık izin hesabı: yazılı hareketler ve hizmet yıllarının kazandırdığı izin, tarih sırasıyla.
/// </summary>
/// <remarks>
/// Kazanılan izin saklanmaz: işe giriş ya da doğum tarihi düzeltilince hesap da kendiliğinden düzelir, her yıl
/// dönümünde çalışacak bir görev gerekmez.
/// </remarks>
public sealed class LeaveAccount
{
    private LeaveAccount(EmploymentPeriod period, IReadOnlyList<LeaveEntry> entries, DateOnly? openedOn)
    {
        Period = period;
        Entries = entries;
        OpenedOn = openedOn;
    }

    public EmploymentPeriod Period { get; }

    /// <summary>Eskiden yeniye; her satırda o satırdan sonraki bakiye.</summary>
    public IReadOnlyList<LeaveEntry> Entries { get; }

    /// <summary>Açılış bakiyesinin günü. Yıllık izin ancak bundan sonra başlayabilir, öncesi açılışın içindedir.</summary>
    public DateOnly? OpenedOn { get; }

    /// <param name="period">Hesabı açılan dönem.</param>
    /// <param name="birthDate">Yaşa bağlı alt sınır için.</param>
    /// <param name="movements">Kişinin hareketleri; başka dönemlere düşenler ayıklanır.</param>
    /// <param name="through">Hesabın son günü. İleri tarihli hareket varsa kazanılan izin onun gününe kadar uzar.</param>
    public static LeaveAccount Open(
        EmploymentPeriod period, DateOnly? birthDate, IEnumerable<LeaveMovement> movements, DateOnly through)
    {
        var own = movements.Where(m => period.Contains(m.Date)).ToList();
        var openedOn = own.Find(m => m.Kind == LeaveMovementKind.Opening)?.Date;
        var last = own.Select(m => m.Date).Append(through).Max();
        var earned = period.CompletedYears(last)
            .Where(y => y.EarnedOn >= AnnualLeaveRules.EffectiveFrom && (openedOn is null || y.EarnedOn > openedOn))
            .Select(y => new LeaveEntry(
                y.EarnedOn, AnnualLeaveRules.DaysFor(y.EarnedOn, y.ServiceYears, birthDate), Movement: null, y.ServiceYears));

        // Aynı günde önce artışlar: yıl dönümünde başlayan izin o gün kazanılan hakla karşılanır.
        var balance = 0m;
        var entries = own
            .Select(m => new LeaveEntry(m.Date, m.Days, m, ServiceYear: null))
            .Concat(earned)
            .OrderBy(e => e.Date)
            .ThenByDescending(e => e.Days)
            .ThenBy(e => e.Movement?.Id)
            .Select(e => e with { Balance = balance += e.Days })
            .ToList();
        return new LeaveAccount(period, entries, openedOn);
    }

    /// <summary>
    /// Bu gün başlayan bir izne ayrılabilecek gün: o günkü ve daha sonraki bakiyelerin en düşüğü. İleride onaylanmış
    /// iznin karşılığı böylece iki kez verilmez.
    /// </summary>
    public decimal AvailableOn(DateOnly date)
    {
        var onDate = Entries.LastOrDefault(e => e.Date <= date)?.Balance ?? 0;
        return Entries.Where(e => e.Date > date).Select(e => e.Balance).Append(onDate).Min();
    }

    /// <summary>
    /// Dönem kayıttan önce başlamış, en az bir hizmet yılı kayıttan önce dolmuş ve açılış girilmemiş: önceki
    /// yıllarda kullanılan izin hesapta yoktur.
    /// </summary>
    public bool LacksOpening(DateOnly registeredOn) =>
        OpenedOn is null && Period.CompletedYears(registeredOn).Any();
}

/// <param name="Movement">Yazılı hareket; hizmet yılının kazandırdığı izinde boştur.</param>
/// <param name="ServiceYear">Kazanılan izinde tamamlanan toplam hizmet yılı.</param>
/// <param name="Balance">Bu satırdan sonraki bakiye.</param>
public sealed record LeaveEntry(
    DateOnly Date, decimal Days, LeaveMovement? Movement, int? ServiceYear, decimal Balance = 0);
