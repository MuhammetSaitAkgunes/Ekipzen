using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;

namespace Ekipzen.Application.Features.Pay;

/// <summary>Adresteki firmanın bir personelinin aylara göre sigorta ve vergi durumu.</summary>
/// <remarks>Personel bu firmada yoksa <see cref="NotFoundException"/>.</remarks>
public interface IPayrollStatusStore
{
    /// <summary>En yenisi önce.</summary>
    Task<IReadOnlyList<PayrollStatusDto>> ListAsync(int employeeId, CancellationToken cancellationToken);

    /// <summary>Aynı içerikle yeniden çağrılırsa yazmaz.</summary>
    /// <param name="version">Düzeltilen kaydın okunduğu andaki sürümü; yeni kayıtta boş.</param>
    /// <exception cref="ConflictException">Bu ayda başka bir kayıt var ya da kayıt bu arada değişmiş.</exception>
    Task SaveAsync(
        int employeeId, DateOnly effectiveFrom, byte[]? version, PayrollStatusValues values, CancellationToken cancellationToken);

    /// <summary>Kayıt zaten yoksa bir şey yapmaz.</summary>
    /// <exception cref="ConflictException">Kayıt bu arada değişmiş.</exception>
    Task DeleteAsync(int employeeId, DateOnly effectiveFrom, byte[] version, CancellationToken cancellationToken);
}

/// <summary>Bilinmeyen alan boş kalır; "yok" ayrıca seçilir.</summary>
/// <param name="Insurance">Sigortalılık durumu.</param>
/// <param name="Incentive">Teşvikin kanun numarası (<see cref="InsuranceIncentives"/>).</param>
/// <param name="Disability">Vergi indiriminin engellilik derecesi.</param>
/// <param name="AppliesMinimumWageExemption">
/// Asgari ücretin vergi istisnası bu işverende mi uygulanıyor; birden çok işvereni olanda yalnız biri uygular.
/// </param>
public sealed record PayrollStatusValues(
    InsuranceStatus? Insurance, string? Incentive, DisabilityDegree? Disability, bool? AppliesMinimumWageExemption)
{
    public bool IsEmpty() => this is { Insurance: null, Incentive: null, Disability: null, AppliesMinimumWageExemption: null };

    /// <summary>Record'un kendi metni bütün alanları yazar; engellilik günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(PayrollStatusValues);
}

/// <param name="EffectiveFrom">Geçerli olduğu ilk ayın ilk günü; her ayda tek kayıt vardır.</param>
/// <param name="Version">Düzeltirken ve silerken geri gönderilir.</param>
/// <param name="IsCurrent">Bu ay geçerli olan. Yeniden işe alınanda önceki dönemin kaydı geçerli değildir.</param>
/// <param name="Values">Kayıt bu firmanın anahtarlarıyla açılamadıysa boş.</param>
public sealed record PayrollStatusDto(DateOnly EffectiveFrom, byte[] Version, bool IsCurrent, PayrollStatusValues? Values)
{
    public override string ToString() => nameof(PayrollStatusDto);
}
