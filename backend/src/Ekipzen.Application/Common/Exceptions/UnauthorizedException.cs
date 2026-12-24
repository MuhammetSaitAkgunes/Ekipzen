namespace Ekipzen.Application.Common.Exceptions;

/// <summary>Kimlik doğrulanamadı (401). Mesaj kullanıcıya gösterilir, bu yüzden hesap hakkında bilgi taşımaz.</summary>
/// <param name="message">Kullanıcıya gösterilen metin.</param>
/// <param name="code">Arayüzün mesaja bakmadan ayırt etmesi gereken durumlarda <see cref="ErrorCodes"/> değeri.</param>
public sealed class UnauthorizedException(string message, string? code = null) : Exception(message)
{
    public string? Code { get; } = code;
}
