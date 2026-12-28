using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Application.Features.Timesheets;

/// <summary>Adresteki firmanın bir personelinin puantaj kayıtlarına yazar.</summary>
/// <remarks>
/// Personel bu firmada yoksa ya da kayıt o personelin değilse <see cref="NotFoundException"/>. Yinelenen istek aynı
/// sonucu döner, ikinci kez yazmaz.
/// </remarks>
public interface ITimesheetStore
{
    /// <param name="replaced">Düzeltmeyse, yerine geçilen kayıt; aynı işlemde geri alınır.</param>
    /// <exception cref="ConflictException">
    /// O günlerde izin ya da başka kayıt var, yerine geçilen kayıt bu arada değişmiş ya da aynı gönderim başka içerikle kaydedilmiş.
    /// </exception>
    Task<TimesheetEntryDto> AddAsync(
        int employeeId, Guid requestId, TimesheetEntryDetails entry, ReplacedEntry? replaced, CancellationToken cancellationToken);

    /// <param name="version">Kaydın okunduğu andaki sürümü.</param>
    /// <exception cref="ConflictException">Kayıt bu arada değişmiş.</exception>
    Task WithdrawAsync(int employeeId, int id, byte[] version, CancellationToken cancellationToken);
}

/// <param name="Version">Kaydın okunduğu andaki sürümü.</param>
public sealed record ReplacedEntry(int Id, byte[] Version);
