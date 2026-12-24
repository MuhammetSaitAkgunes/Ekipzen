namespace Ekipzen.Application.Features.Auth;

public sealed record UserDto(string Id, string Name, string Email);

/// <summary>Firma ve rol bilerek yoktur: aktif firma adrestedir, rol her istekte erişim kaydından okunur.</summary>
public sealed record AuthResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    string RefreshToken,
    UserDto User);
