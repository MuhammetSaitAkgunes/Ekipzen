using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Payroll.WorkPay;
using FluentValidation;

namespace Ekipzen.Application.Features.Pay;

/// <summary>Adresteki firmanın bir personelinin ücretleri.</summary>
/// <remarks>Personel bu firmada yoksa <see cref="NotFoundException"/>.</remarks>
public interface IWageStore
{
    Task<WagesDto> ListAsync(int employeeId, CancellationToken cancellationToken);

    /// <summary>Aynı içerikle yeniden çağrılırsa yazmaz.</summary>
    /// <param name="version">Düzeltilen ücretin okunduğu andaki sürümü; yeni ücrette boş.</param>
    /// <exception cref="ValidationException">Yeni ücret ne ay başından ne yeniden işe giriş gününden başlıyor.</exception>
    /// <exception cref="ConflictException">Bu ayda başka bir ücret var ya da ücret bu arada değişmiş.</exception>
    Task SaveAsync(
        int employeeId, DateOnly effectiveFrom, byte[]? version, WageTerms wage, CancellationToken cancellationToken);

    /// <summary>Ücret zaten yoksa bir şey yapmaz.</summary>
    /// <exception cref="ConflictException">Ücret bu arada değişmiş.</exception>
    Task DeleteAsync(int employeeId, DateOnly effectiveFrom, byte[] version, CancellationToken cancellationToken);
}
