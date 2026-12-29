namespace Ekipzen.Domain.Platform;

/// <summary>Kendiliğinden giden hatırlatmaların türleri. Müşavir her birini ayrı ayrı kapatabilir. Sayılar saklanır, değişmez.</summary>
[Flags]
public enum ReminderCategories
{
    None = 0,

    /// <summary>Firmaya: biten ay kapatılmadı.</summary>
    MonthClosing = 1,

    /// <summary>Firmaya adıyla, müşavire sayıyla: belgenin süresi yaklaşıyor ya da geçti.</summary>
    DocumentExpiry = 2,

    /// <summary>Firmaya: zorunlu belge hiç yüklenmedi.</summary>
    MissingDocuments = 4,

    /// <summary>Müşavire: firma ayı kapattı, bordrosu onay bekliyor.</summary>
    PayrollApproval = 8,
}
