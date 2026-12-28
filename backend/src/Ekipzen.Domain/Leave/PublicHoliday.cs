namespace Ekipzen.Domain.Leave;

/// <param name="Name">Aynı güne iki tatil rastlarsa ikisinin adı da yazar.</param>
/// <param name="IsHalfDay">Tatil saat 13.00'te başlar; günün ilk yarısı çalışma günüdür.</param>
public sealed record PublicHoliday(DateOnly Date, string Name, bool IsHalfDay);
