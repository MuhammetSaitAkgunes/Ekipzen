using Ekipzen.Application.Common.Email;

namespace Ekipzen.Infrastructure.Personnel;

/// <summary>
/// Hesabı zaten olan kişiye haber. Davet almayacağı için gider; firma, kişinin Ekipzen hesabı olup olmadığını e-postanın
/// gidip gitmediğinden de öğrenemez. Firma adını yazmaz: ileti şifresizdir, firma girişten sonra ekrandadır.
/// </summary>
internal static class EmployeeLoginEmail
{
    public static EmailMessage Compose(string address, string baseUrl) => new(
        address,
        "Ekipzen: yeni firma",
        $"""
         Merhaba,

         Ekipzen hesabınıza çalışan olarak bir firma eklendi. İzin istemek ve belge göndermek için var olan hesabınızla
         giriş yapın:
         {baseUrl.TrimEnd('/')}/app

         Bunu beklemiyorsanız bir şey yapmanız gerekmez.
         """);
}
