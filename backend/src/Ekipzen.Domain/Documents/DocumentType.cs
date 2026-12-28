namespace Ekipzen.Domain.Documents;

/// <param name="Code">Kayıtlarda duran değer. Bir kez yayımlandıktan sonra değişmez ve listeden çıkmaz.</param>
/// <param name="Requirement">Eksik belge listesi buna bakar.</param>
/// <param name="HasExpiry">Bu belgenin süresi dolabilir; form son tarihi sorar. Tarih yine de isteğe bağlıdır.</param>
/// <param name="IsMixed">
/// Altında birbiriyle ilgisiz belgeler toplanır: ileri tarihli olan ötekinin yenisi sayılmaz, ikisinin süresi de izlenir.
/// </param>
/// <param name="ForEmployee">
/// Çalışanın kendi girişinden bu türle yapabildiği. Yazılmayan tür çalışana kapalıdır: yeni tür yanlışlıkla açılmaz.
/// </param>
public sealed record DocumentType(
    string Code,
    string Name,
    DocumentRequirement Requirement = DocumentRequirement.Optional,
    bool HasExpiry = false,
    bool IsMixed = false,
    EmployeeDocumentUse ForEmployee = EmployeeDocumentUse.None)
{
    public bool EmployeeCanSend => ForEmployee is EmployeeDocumentUse.Send or EmployeeDocumentUse.SendAndView;

    /// <summary>Arşivdeki belgeyi görür. Kendi gönderdiğini türü ne olursa olsun görür.</summary>
    public bool EmployeeCanView => ForEmployee is EmployeeDocumentUse.View or EmployeeDocumentUse.SendAndView;
}

public enum EmployeeDocumentUse
{
    /// <summary>Çalışan bu türden bir belgenin varlığını bile görmez.</summary>
    None,

    /// <summary>Gönderir, ama arşivde duranını görmez: altında firmanın kendi evrakı da olabilir.</summary>
    Send,

    /// <summary>Yalnız görür; firmanın hazırladığı ya da kişiye imzalattığı belge.</summary>
    View,

    SendAndView,
}

public enum DocumentRequirement
{
    /// <summary>Kişiye ya da işe göre gerekir; yokluğu eksik sayılmaz.</summary>
    Optional,

    /// <summary>Her personelde bulunmalı.</summary>
    Always,

    /// <summary>Yalnız işten ayrılan personelde bulunmalı.</summary>
    AfterTermination,
}

public sealed record DocumentCategory(string Code, string Name, IReadOnlyList<DocumentType> Types);
