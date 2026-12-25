namespace Ekipzen.Application.Common.Exceptions;

/// <summary>İstek geçerli ama kayıtların şu anki durumuyla çelişiyor (409). Mesaj çağırana gösterilir.</summary>
/// <param name="message">Çağırana gösterilen metin.</param>
/// <param name="code">Arayüzün mesaja bakmadan ayırt etmesi gereken durumlarda <see cref="ErrorCodes"/> değeri.</param>
/// <param name="recordId">Çelişilen kayıt; arayüz ona bağlantı verebilir. Yalnız çağıranın görebildiği kayıt yazılır.</param>
public sealed class ConflictException(string message, string? code = null, int? recordId = null) : Exception(message)
{
    public string? Code { get; } = code;

    public int? RecordId { get; } = recordId;
}
