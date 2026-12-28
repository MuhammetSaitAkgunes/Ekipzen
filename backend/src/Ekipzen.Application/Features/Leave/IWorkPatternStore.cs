using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Application.Features.Leave;

/// <summary>Adresteki firmanın ve personelinin çalışma düzenleri.</summary>
/// <remarks>Personel numarası boşsa firmanın düzenidir. Personel bu firmada yoksa <see cref="NotFoundException"/>.</remarks>
public interface IWorkPatternStore
{
    Task<IReadOnlyList<WorkPatternDto>> ListAsync(int? employeeId, CancellationToken cancellationToken);

    /// <summary>Aynı içerikle yeniden çağrılırsa yazmaz, var olanı döner.</summary>
    /// <exception cref="ConflictException">Bu tarihte başka bir düzen var ya da düzen bu arada değişmiş.</exception>
    Task<WorkPatternDto> SaveAsync(
        int? employeeId, DateOnly effectiveFrom, byte[]? version, IReadOnlyList<WorkDay> days,
        CancellationToken cancellationToken);

    /// <summary>Düzen zaten yoksa bir şey yapmaz.</summary>
    /// <exception cref="ConflictException">Düzen tam silinirken başkası düzeltti.</exception>
    Task DeleteAsync(int? employeeId, DateOnly effectiveFrom, CancellationToken cancellationToken);
}
