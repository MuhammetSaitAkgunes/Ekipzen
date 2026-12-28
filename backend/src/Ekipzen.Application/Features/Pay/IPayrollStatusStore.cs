using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using FluentValidation;

namespace Ekipzen.Application.Features.Pay;

/// <summary>Adresteki firmanın bir personelinin aylara göre sigorta ve vergi durumu.</summary>
/// <remarks>Personel bu firmada yoksa <see cref="NotFoundException"/>.</remarks>
public interface IPayrollStatusStore
{
    Task<PayrollStatusesDto> ListAsync(int employeeId, CancellationToken cancellationToken);

    /// <summary>Aynı içerikle yeniden çağrılırsa yazmaz.</summary>
    /// <param name="version">Düzeltilen kaydın okunduğu andaki sürümü; yeni kayıtta boş.</param>
    /// <exception cref="ValidationException">Yeni kayıt ne ay başından ne yeniden işe giriş gününden başlıyor.</exception>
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

/// <param name="Rehires">Kişinin yeniden işe alınışları, en yenisi önce. Kayıt her birinden sonra yeniden yazılır.</param>
/// <param name="Statuses">En yenisi önce.</param>
public sealed record PayrollStatusesDto(IReadOnlyList<RehireDto> Rehires, IReadOnlyList<PayrollStatusDto> Statuses);

/// <param name="HiredOn">Yeniden işe giriş günü.</param>
/// <param name="TermsFrom">
/// Bu günden önce başlayan kayıt eski dönemindir. Ayın ilk günü değilse eski dönem aynı ay içinde bitmiştir ve yeni dönemin
/// kaydı <paramref name="HiredOn"/> gününden başlar.
/// </param>
public sealed record RehireDto(DateOnly HiredOn, DateOnly TermsFrom);

/// <param name="EffectiveFrom">Geçerli olduğu ilk gün: ayın ilk günü ya da yeniden işe giriş günü.</param>
/// <param name="Version">Düzeltirken ve silerken geri gönderilir.</param>
/// <param name="IsCurrent">Bu ay geçerli olan. Önceki dönemin kaydı yeni dönemde geçerli değildir.</param>
/// <param name="Values">Kayıt bu firmanın anahtarlarıyla açılamadıysa boş.</param>
public sealed record PayrollStatusDto(DateOnly EffectiveFrom, byte[] Version, bool IsCurrent, PayrollStatusValues? Values)
{
    public override string ToString() => nameof(PayrollStatusDto);
}
