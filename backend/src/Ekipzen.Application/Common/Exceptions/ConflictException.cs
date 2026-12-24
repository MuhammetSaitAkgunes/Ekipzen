namespace Ekipzen.Application.Common.Exceptions;

/// <summary>İstek geçerli ama kayıtların şu anki durumuyla çelişiyor (409). Mesaj çağırana gösterilir.</summary>
public sealed class ConflictException(string message) : Exception(message);
