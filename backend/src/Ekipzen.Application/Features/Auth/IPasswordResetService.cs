namespace Ekipzen.Application.Features.Auth;

public interface IPasswordResetService
{
    /// <summary>
    /// Bağlantıyı arka planda gönderir. Hiçbir şey dönmez: hesabın var olup olmadığı ne yanıttan ne de
    /// yanıtın süresinden anlaşılmalı.
    /// </summary>
    void Request(string email);

    /// <summary>
    /// Parolayı değiştirir ve bütün oturumları kapatır. Oturum açmaz, iki adımlı girişe dokunmaz;
    /// kişi yeni parolası ve doğrulama koduyla girer.
    /// </summary>
    Task ResetAsync(string email, string token, string newPassword, CancellationToken cancellationToken);
}
