namespace Ekipzen.Application.Common.Exceptions;

/// <summary>
/// İstenen kayıt yok ya da çağıranın ona yetkisi yok (404). İkisi aynı yanıtı alır; mesaj hangisi
/// olduğunu söylemez.
/// </summary>
public sealed class NotFoundException(string message) : Exception(message);
