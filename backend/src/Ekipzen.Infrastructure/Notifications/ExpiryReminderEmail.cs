using System.Text;
using Ekipzen.Application.Common.Email;

namespace Ekipzen.Infrastructure.Notifications;

/// <summary>
/// E-posta şifresiz bir kanaldır: yalnız sayı ve bağlantı taşır. Personel, belge ve firma adı eklenmez; onlar
/// girişten sonra ekrandadır.
/// </summary>
internal static class ExpiryReminderEmail
{
    private const string Page = "app/belge-sureleri";

    /// <param name="address">Alıcının adresi.</param>
    /// <param name="name">Alıcının kendi adı.</param>
    /// <param name="counts">Bu iletide ilk kez haber verilenler.</param>
    /// <param name="baseUrl">Uygulamanın adresi.</param>
    public static EmailMessage Compose(string address, string name, ReminderCounts counts, string baseUrl)
    {
        var body = new StringBuilder($"Merhaba {name},\n\nPersonel dosyalarında süresi yaklaşan ya da geçen belgeler var:\n");
        if (counts.Approaching > 0)
        {
            body.Append($"- Süresi yaklaşan: {counts.Approaching}\n");
        }

        if (counts.Expired > 0)
        {
            body.Append($"- Süresi geçen: {counts.Expired}\n");
        }

        body.Append($"- Firma sayısı: {counts.Companies}\n\n");
        body.Append("Sayılar, size daha önce haber verilenleri içermez. Tam listeyi görmek için giriş yapın:\n");
        body.Append($"{baseUrl.TrimEnd('/')}/{Page}\n");
        return new EmailMessage(address, "Ekipzen: süresi dolan belgeler", body.ToString());
    }
}

internal sealed record ReminderCounts(int Approaching, int Expired, int Companies);
