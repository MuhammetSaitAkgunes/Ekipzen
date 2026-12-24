namespace Ekipzen.Application.Features.Auth;

/// <summary>Giriş, oturum ve parola. Application katmanı Identity paketlerine bağlanmasın diye soyuttur.</summary>
public interface IIdentityService
{
    Task<AuthResponse> LoginAsync(string email, string password, CancellationToken cancellationToken);

    /// <summary>Yenileme token'ı tek kullanımlıktır; ikinci kez gelirse oturumun tamamı kapanır.</summary>
    Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    /// <summary>Bilinmeyen token'da da başarılıdır: çıkış zaten yapılmış demektir.</summary>
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken);

    /// <summary>Kişinin bütün oturumlarını kapatır ve çağırana yeni bir oturum açar.</summary>
    Task<AuthResponse> ChangePasswordAsync(
        string userId, string currentPassword, string newPassword, CancellationToken cancellationToken);

    Task<UserDto?> FindUserAsync(string userId, CancellationToken cancellationToken);
}
