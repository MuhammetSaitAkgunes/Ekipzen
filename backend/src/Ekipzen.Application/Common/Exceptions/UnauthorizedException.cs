namespace Ekipzen.Application.Common.Exceptions;

/// <summary>Kimlik doğrulanamadı (401). Mesaj kullanıcıya gösterilir, bu yüzden hesap hakkında bilgi taşımaz.</summary>
public sealed class UnauthorizedException(string message) : Exception(message);
