using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Application.Features.Pay;

/// <summary>Adresteki firmanın ve personelinin hesap kuralları.</summary>
/// <remarks>Personel numarası boşsa firmanın kuralıdır. Personel bu firmada yoksa <see cref="NotFoundException"/>.</remarks>
public interface IPayRuleStore
{
    Task<PayRulesDto> ReadAsync(int? employeeId, CancellationToken cancellationToken);

    /// <summary>Aynı içerikle yeniden çağrılırsa yazmaz.</summary>
    /// <param name="version">Düzeltilen kuralın okunduğu andaki sürümü; yeni kuralda boş.</param>
    /// <exception cref="ConflictException">Bu ayda başka bir kural var ya da kural bu arada değişmiş.</exception>
    Task SaveAsync(
        int? employeeId, DateOnly effectiveFrom, byte[]? version, IReadOnlyList<PayRuleValue> values,
        CancellationToken cancellationToken);

    /// <summary>Kural zaten yoksa bir şey yapmaz.</summary>
    /// <exception cref="ConflictException">Kural bu arada değişmiş.</exception>
    Task DeleteAsync(int? employeeId, DateOnly effectiveFrom, byte[] version, CancellationToken cancellationToken);
}
