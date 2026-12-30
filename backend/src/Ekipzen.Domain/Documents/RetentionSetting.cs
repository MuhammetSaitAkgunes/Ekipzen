using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Documents;

/// <summary>
/// Firmanın seçtiği saklama süresi. Satır değişmez: yeni süre yeni satırdır, eskiler kimin ne zaman ne seçtiğinin geçmişidir.
/// Hiç satır yoksa <see cref="DefaultYears"/> geçerlidir.
/// </summary>
public sealed class RetentionSetting : ITenantScoped
{
    public const int DefaultYears = 5;

    public const int MinYears = 1;

    /// <summary>Mevzuatta bulunan en uzun süre: kanserojen maddelerle ve asbestle çalışanın sağlık kaydı.</summary>
    public const int MaxYears = 40;

    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public required int Years { get; init; }

    /// <summary>Kişinin değiştirdiği satır, ilk seçimde boş. Tek olduğu için iki kişi aynı satırın yerine yazamaz.</summary>
    public required int? PreviousId { get; init; }

    public required DateTime SetAtUtc { get; init; }

    public required string SetByUserId { get; init; }

    /// <summary>O andaki adı.</summary>
    public required string SetByName { get; init; }
}
