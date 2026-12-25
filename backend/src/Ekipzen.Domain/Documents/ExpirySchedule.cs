namespace Ekipzen.Domain.Documents;

/// <summary>
/// Süresi dolan belgeler için ne zaman haber verileceği. Ekran da e-posta da buraya bakar; gün eklemek,
/// çıkarmak ya da değiştirmek için yalnız <see cref="Stages"/> değişir.
/// </summary>
public static class ExpirySchedule
{
    /// <summary>
    /// Son tarihe kalan gün; her basamak için kişiye bir kez haber verilir. Eksi bir, son tarihin geçtiği gündür:
    /// son tarihte belge hâlâ geçerlidir.
    /// </summary>
    public static IReadOnlyList<int> Stages { get; } = [30, 7, -1];

    /// <summary>Bir belge son tarihine bu kadar gün kala listeye girer.</summary>
    public static int WarningDays => Stages.Max();

    /// <summary>
    /// Belgenin bugün bulunduğu basamak. Araya giren günlerde istek gelmemişse atlanan basamaklar ayrıca
    /// bildirilmez, yalnız varılan bildirilir.
    /// </summary>
    /// <param name="expiresOn">En çok <see cref="WarningDays"/> gün sonrası.</param>
    /// <param name="today">Türkiye'deki tarih.</param>
    public static int StageOn(DateOnly expiresOn, DateOnly today)
    {
        var daysLeft = expiresOn.DayNumber - today.DayNumber;
        return Stages.Where(stage => daysLeft <= stage).Min();
    }
}
