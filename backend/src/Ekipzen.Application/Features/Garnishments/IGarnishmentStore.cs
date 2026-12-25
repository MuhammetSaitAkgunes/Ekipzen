using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Application.Features.Garnishments;

/// <summary>Adresteki firmanın bir personelinin icra kayıtları. Silme yoktur, biten dosya kapanır.</summary>
/// <remarks>Personel bu firmada yoksa ya da kayıt o personelin değilse <see cref="NotFoundException"/>.</remarks>
public interface IGarnishmentStore
{
    /// <summary>Önce kapanmamışlar kesinti sırasıyla, sonra kapananlar en yeniden eskiye.</summary>
    Task<IReadOnlyList<GarnishmentDto>> ListAsync(int employeeId, CancellationToken cancellationToken);

    /// <summary>
    /// Yeni dosya sıranın sonuna eklenir. Aynı <paramref name="requestId"/> ve aynı içerikle yeniden
    /// çağrılırsa ikinci bir kayıt açmaz, ilkini döner.
    /// </summary>
    /// <exception cref="ConflictException">
    /// Dosya bu personelde kayıtlı ya da aynı gönderim başka bir içerikle zaten kaydedilmiş.
    /// </exception>
    Task<GarnishmentDto> CreateAsync(
        int employeeId, Guid requestId, GarnishmentCard card, CancellationToken cancellationToken);

    /// <summary>Kapanan dosya sıradan çıkar; yeniden açılan sıranın sonuna girer.</summary>
    /// <param name="version">Kaydın okunduğu andaki sürümü.</param>
    /// <exception cref="ConflictException">Kayıt bu arada değişmiş ya da dosya başka bir kayıtta var.</exception>
    Task<GarnishmentDto> UpdateAsync(
        int employeeId, int id, byte[] version, GarnishmentCard card, CancellationToken cancellationToken);

    /// <param name="seen">Kişinin ekranda gördüğü sıra.</param>
    /// <param name="wanted">Aynı dosyalar, istenen sırayla.</param>
    /// <exception cref="ConflictException">Sıra bu arada değişmiş, bir dosya eklenmiş ya da kapanmış.</exception>
    Task<IReadOnlyList<GarnishmentDto>> ReorderAsync(
        int employeeId, IReadOnlyList<int> seen, IReadOnlyList<int> wanted, CancellationToken cancellationToken);
}

/// <param name="Version">Düzeltirken geri gönderilir.</param>
public sealed record GarnishmentDto(int Id, byte[] Version, GarnishmentCard Garnishment);
