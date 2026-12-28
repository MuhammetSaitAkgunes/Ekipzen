namespace Ekipzen.Application.Features.Access;

/// <summary>Kurulmuş bir firmaya erişim açar ve kapatır. Firma ilk yetkilisini kurulumda alır.</summary>
public interface IAccessManager
{
    /// <summary>
    /// Kişinin hesabı yoksa davet eder, sonra erişimi açar. Aynı istek tekrarlanırsa ikinci erişim
    /// açılmaz; kişi parolasını henüz belirlememişse daveti yenilenir. Kapatılmış müşavir erişimi aynı
    /// onayla yeniden açılmaz.
    /// </summary>
    Task<GrantAccessResult> GrantAsync(GrantAccessCommand request, CancellationToken cancellationToken);

    /// <summary>
    /// Kişinin bu firmadaki bütün erişimini kapatır; aynı firmada çalışan girişi de varsa o da kapanır. Kayıtlar ve
    /// firmanın onayı kanıt olarak kalır.
    /// </summary>
    Task RevokeAsync(RevokeAccessCommand request, CancellationToken cancellationToken);
}
