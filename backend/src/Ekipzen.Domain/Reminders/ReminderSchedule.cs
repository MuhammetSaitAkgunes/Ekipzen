namespace Ekipzen.Domain.Reminders;

/// <summary>
/// Kendiliğinden giden, iş bitene kadar yinelenen hatırlatmaların günü. Belge süresinin günleri <c>ExpirySchedule</c> içindedir.
/// </summary>
/// <remarks>
/// Hafta takvime değil son gidişe bağlıdır: istek birkaç gün gelmezse geciken hatırlatma bir kez gider, sonraki yedi gün sonradır.
/// </remarks>
public static class ReminderSchedule
{
    public const int RepeatDays = 7;

    /// <param name="last">Bu türün kişiye son gittiği gün; hiç gitmediyse boş.</param>
    /// <param name="today">Türkiye'deki tarih.</param>
    /// <param name="hasNewWork">Son gidişten sonra yeni bir iş çıktı mı (ay bitti, ay kapandı)? Çıktıysa hafta beklenmez.</param>
    public static bool IsDue(DateOnly? last, DateOnly today, bool hasNewWork) =>
        last is not { } day || hasNewWork || today.DayNumber - day.DayNumber >= RepeatDays;
}
