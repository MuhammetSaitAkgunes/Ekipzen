namespace Ekipzen.Application.Common.Exceptions;

/// <summary>Kimlik belli ama kişi önce başka bir şeyi tamamlamalı (403). Mesaj kullanıcıya gösterilir.</summary>
/// <param name="message">Kullanıcıya gösterilen metin.</param>
/// <param name="code">Arayüzün hangi ekrana gideceğini söyleyen <see cref="ErrorCodes"/> değeri.</param>
public sealed class ForbiddenException(string message, string code) : Exception(message)
{
    public string Code { get; } = code;
}
