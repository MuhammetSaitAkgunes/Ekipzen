using System.Text;
using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Email;

namespace Ekipzen.Infrastructure.Notifications;

/// <summary>
/// Müşavire kendi işini hatırlatan e-posta: hangi firmanın hangi ayı bordro onayı bekliyor, kaç belgenin süresi doluyor. Şifresiz bir
/// kanaldır: personel adı, belge adı ve tutar yazılmaz, onlar girişten sonra ekrandadır.
/// </summary>
internal static class AdvisorReminderEmail
{
    /// <param name="address">Alıcının adresi.</param>
    /// <param name="name">Alıcının kendi adı.</param>
    /// <param name="payrolls">Onay bekleyen aylar, firma firma.</param>
    /// <param name="documents">Bu iletide ilk kez haber verilen belgeler; yoksa boş.</param>
    /// <param name="baseUrl">Uygulamanın adresi.</param>
    public static EmailMessage Compose(
        string address, string name, IReadOnlyList<PayrollsToApprove> payrolls, DocumentCounts? documents, string baseUrl)
    {
        var app = $"{baseUrl.TrimEnd('/')}/app";
        var body = new StringBuilder($"Merhaba {InputText.Clean(name)},\n");
        if (payrolls.Count > 0)
        {
            body.Append("\nBordro onayınızı bekleyen aylar:\n");
            foreach (var company in payrolls)
            {
                var months = company.Months.Select(month => month.ToString("MMMM yyyy", TurkishText.Culture));
                body.Append($"- {InputText.Clean(company.CompanyName)}: {string.Join(", ", months)}\n");
            }

            body.Append($"Onaylamak için giriş yapın:\n{app}/musavir-paneli\n");
        }

        if (documents is not null)
        {
            body.Append("\nPersonel dosyalarında süresi yaklaşan ya da geçen belgeler var:\n");
            AppendCount(body, "Süresi yaklaşan", documents.Approaching);
            AppendCount(body, "Süresi geçen", documents.Expired);
            AppendCount(body, "Firma sayısı", documents.Companies);
            body.Append($"Sayılar, size daha önce haber verilenleri içermez. Tam liste:\n{app}/belge-sureleri\n");
        }

        body.Append($"\nHangi hatırlatmaların gideceğini buradan seçersiniz:\n{app}/hatirlatmalar\n");
        return new EmailMessage(address, "Ekipzen: bekleyen işleriniz", body.ToString());
    }

    private static void AppendCount(StringBuilder body, string label, int count)
    {
        if (count > 0)
        {
            body.Append($"- {label}: {count}\n");
        }
    }
}

/// <param name="Months">Ayların ilk günleri, eskiden yeniye.</param>
internal sealed record PayrollsToApprove(string CompanyName, IReadOnlyList<DateOnly> Months);

internal sealed record DocumentCounts(int Approaching, int Expired, int Companies);
