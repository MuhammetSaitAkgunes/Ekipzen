using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Application.Features.Leave;

/// <summary>Adresteki firmanın bir personelinin izinlerine yazar.</summary>
/// <remarks>
/// Personel bu firmada yoksa ya da izin o personelin değilse <see cref="NotFoundException"/>. Yinelenen istek aynı
/// sonucu döner, ikinci kez yazmaz.
/// </remarks>
public interface ILeaveStore
{
    /// <param name="byEmployee">Talebi çalışan kendi girişinden açıyor.</param>
    /// <exception cref="ConflictException">O günlerde başka izin var ya da aynı gönderim başka içerikle kaydedilmiş.</exception>
    Task<LeaveRequestDto> CreateAsync(
        int employeeId, Guid requestId, LeaveDetails leave, bool byEmployee, CancellationToken cancellationToken);

    /// <summary>Çalışan, kendi açtığı ve karar verilmemiş talepten vazgeçer. Onaylı izni yalnız firma iptal eder.</summary>
    /// <exception cref="ConflictException">Talep bu arada değişmiş ya da çalışanın geri alabileceği bir talep değil.</exception>
    Task<LeaveRequestDto> TakeBackAsync(int employeeId, int id, byte[] version, CancellationToken cancellationToken);

    /// <param name="version">Talebin okunduğu andaki sürümü.</param>
    /// <param name="allowOverdraft">Kişi bakiyenin eksiye düşeceğini gördü ve kabul etti (avans izin).</param>
    /// <exception cref="ConflictException">Talep bu arada değişmiş ya da bakiye yetmiyor.</exception>
    Task<LeaveRequestDto> ApproveAsync(
        int employeeId, int id, byte[] version, bool allowOverdraft, CancellationToken cancellationToken);

    /// <exception cref="ConflictException">Talep bu arada değişmiş.</exception>
    Task<LeaveRequestDto> RejectAsync(
        int employeeId, int id, byte[] version, LeaveClosingNotes notes, CancellationToken cancellationToken);

    /// <summary>Onaylı izinde düşülen gün aynen geri döner.</summary>
    /// <exception cref="ConflictException">Talep bu arada değişmiş ya da iptal edilecek durumda değil.</exception>
    Task<LeaveRequestDto> CancelAsync(
        int employeeId, int id, byte[] version, LeaveClosingNotes notes, CancellationToken cancellationToken);

    /// <summary>Açılış bakiyesini ya da düzeltmeyi deftere yazar.</summary>
    /// <exception cref="ConflictException">Dönemin açılışı var ya da tarih, defterdeki kayıtlarla çelişiyor.</exception>
    Task AdjustAsync(int employeeId, Guid requestId, LeaveAdjustment adjustment, CancellationToken cancellationToken);
}
