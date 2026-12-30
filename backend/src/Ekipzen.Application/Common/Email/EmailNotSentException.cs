namespace Ekipzen.Application.Common.Email;

/// <summary>İleti sunucuya hiç verilmeden kalan gönderim: bağlanılamadı, giriş reddedildi ya da adres okunamadı. İleti kesin gitmemiştir.</summary>
public sealed class EmailNotSentException(Exception cause) : Exception("E-posta sunucuya verilemedi.", cause);
