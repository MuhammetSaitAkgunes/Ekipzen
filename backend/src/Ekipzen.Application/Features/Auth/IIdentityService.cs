using Ekipzen.Application.Common;

namespace Ekipzen.Application.Features.Auth;

/// <summary>Giriş, oturum ve parola. Application katmanı Identity paketlerine bağlanmasın diye soyuttur.</summary>
public interface IIdentityService
{
    /// <summary>İki adımlı girişi kurmuş kişide parola tek başına oturum açmaz, kod da gerekir.</summary>
    Task<AuthResponse> LoginAsync(string email, string password, string? code, CancellationToken cancellationToken);

    /// <summary>Yenileme token'ı tek kullanımlıktır; ikinci kez gelirse oturumun tamamı kapanır.</summary>
    Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    /// <summary>Bilinmeyen token'da da başarılıdır: çıkış zaten yapılmış demektir.</summary>
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken);

    /// <summary>Kişinin bütün oturumlarını kapatır ve çağırana yeni bir oturum açar.</summary>
    Task<AuthResponse> ChangePasswordAsync(
        UserSession session, string currentPassword, string newPassword, CancellationToken cancellationToken);

    /// <summary>
    /// Uygulamanın ürettiği ilk kodla iki adımlı girişi açar. Kodsuz açılmış bütün oturumlar kapanır,
    /// çağırana yeni bir oturum açılır.
    /// </summary>
    Task<AuthResponse> EnableTwoFactorAsync(
        UserSession session, string password, string code, CancellationToken cancellationToken);

    Task<UserDto?> FindUserAsync(string userId, CancellationToken cancellationToken);
}
