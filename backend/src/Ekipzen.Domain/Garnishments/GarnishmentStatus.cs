namespace Ekipzen.Domain.Garnishments;

public enum GarnishmentStatus
{
    /// <summary>Haciz sürüyor: kesiliyor ya da sırasını bekliyor.</summary>
    Open,

    /// <summary>İcra dairesinin yazısıyla durdu, kalkmadı. Sırasını korur.</summary>
    Suspended,

    /// <summary>Borç bitti ya da haciz kalktı. Kayıt silinmez, sıradan çıkar.</summary>
    Closed,
}
