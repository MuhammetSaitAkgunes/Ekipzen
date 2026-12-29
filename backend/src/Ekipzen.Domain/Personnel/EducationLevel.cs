namespace Ekipzen.Domain.Personnel;

/// <summary>
/// Öğrenim durumu. SGK'nın işe giriş bildirgesi yüksekokul ile üniversiteyi tek seçenekte toplar, bordro programları
/// ayırır; bu yüzden kartta ayrıdırlar.
/// </summary>
public enum EducationLevel
{
    NotLiterate,
    PrimarySchool,
    MiddleSchool,
    HighSchool,

    /// <summary>
    /// "Yüksekokul ya da üniversite" diye yazılmış, hangisi olduğu bilinmiyor. İkisi ayrılmadan önceki kayıtlar da
    /// böyledir; tahmin edilmez, kişi kartta seçer.
    /// </summary>
    HigherEducation,

    /// <summary>Yüksekokul, meslek yüksekokulu.</summary>
    College,

    University,
    Masters,
    Doctorate,
}
