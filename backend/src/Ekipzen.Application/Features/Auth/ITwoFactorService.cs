using Ekipzen.Application.Common;

namespace Ekipzen.Application.Features.Auth;

/// <summary>Doğrulama uygulamasının anahtarı. Kurulumu bitirmek oturum açtığı için <see cref="IIdentityService"/> içindedir.</summary>
public interface ITwoFactorService
{
    /// <summary>Her çağrıda yeni anahtar üretir ve öncekini geçersiz kılar. Kurulum bitmişse çalışmaz.</summary>
    Task<TwoFactorSetup> SetUpAsync(UserSession session, CancellationToken cancellationToken);

    /// <summary>
    /// Anahtarı geçersiz kılar, kişinin bütün oturumlarını kapatır. Kişi parolasıyla girip kurulumu
    /// yeniden yapana kadar firma verisine ulaşamaz.
    /// </summary>
    Task ResetAsync(string email, CancellationToken cancellationToken);
}
