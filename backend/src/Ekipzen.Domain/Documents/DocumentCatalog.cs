using static Ekipzen.Domain.Documents.DocumentRequirement;
using static Ekipzen.Domain.Documents.EmployeeDocumentUse;

namespace Ekipzen.Domain.Documents;

/// <summary>
/// Özlük dosyasının kategorileri ve belge türleri, ekrandaki sırasıyla. Tür eklemek, adını, zorunluluğunu ya da
/// kategorisini değiştirmek yalnız buraya bir satırdır; veritabanı ve ekran değişmez.
/// </summary>
/// <remarks>
/// İş Kanunu'nun 75. maddesi belgeleri tek tek saymaz. Zorunlu işaretliler, bir kanunun her çalışan için
/// istediği ya da ispatını işverene bıraktığı belgelerdir; yaygın ama kişiye ve işe bağlı olanlar isteğe bağlıdır.
/// Çalışana açılanlar (<see cref="EmployeeDocumentUse"/>) kendisinin getirdiği ya da kendisine verilen belgelerdir. İcra
/// yazısı, kesinti, tutanak, uyarı ve ayrılış evrakı firmanın kendi işidir; ücret yazan belgeler (sözleşme, ek
/// sözleşme, pusula) de çalışan ücretini burada görmediği için kapalıdır.
/// </remarks>
public static class DocumentCatalog
{
    public static IReadOnlyList<DocumentCategory> Categories { get; } =
    [
        new("identity", "Kimlik ve işe başvuru",
        [
            new("identity_card", "Kimlik fotokopisi", Always, ForEmployee: SendAndView),
            new("residence_record", "Yerleşim yeri belgesi (ikametgâh)", ForEmployee: SendAndView),
            new("family_register", "Nüfus kayıt örneği", ForEmployee: SendAndView),
            new("photo", "Vesikalık fotoğraf", ForEmployee: SendAndView),
            new("diploma", "Diploma ya da öğrenim belgesi", ForEmployee: SendAndView),
            new("vocational_certificate", "Mesleki yeterlilik ya da ustalık belgesi", HasExpiry: true, ForEmployee: SendAndView),
            new("criminal_record", "Adli sicil kaydı", ForEmployee: SendAndView),
            new("military_status", "Askerlik durum belgesi", HasExpiry: true, ForEmployee: SendAndView),
            new("driving_license", "Sürücü belgesi", HasExpiry: true, ForEmployee: SendAndView),
            new("work_permit", "Çalışma izni (yabancı personel)", HasExpiry: true, ForEmployee: SendAndView),
            new("job_application", "İş başvuru formu ya da özgeçmiş"),
        ]),
        new("employment", "Sözleşme ve SGK",
        [
            new("employment_contract", "İş sözleşmesi", Always, HasExpiry: true),
            new("sgk_entry", "SGK işe giriş bildirgesi", Always, ForEmployee: View),
            new("privacy_notice", "KVKK aydınlatma metni", Always, ForEmployee: View),
            new("explicit_consent", "Açık rıza beyanı", ForEmployee: View),
            new("contract_amendment", "Ek sözleşme ya da görev değişikliği"),
            new("job_description", "Görev tanımı", ForEmployee: View),
            new("overtime_consent", "Fazla çalışma onayı", ForEmployee: View),
            new("family_status", "Aile durumu bildirimi", ForEmployee: SendAndView),
        ]),
        new("health", "Sağlık",
        [
            new("health_report", "Sağlık raporu (işe giriş ve periyodik)", Always, HasExpiry: true, ForEmployee: SendAndView),
            new("sick_leave_report", "İstirahat raporu", ForEmployee: SendAndView),
            new("disability_report", "Engelli sağlık kurulu raporu", HasExpiry: true, ForEmployee: SendAndView),
            new("other_health", "Diğer sağlık belgesi", HasExpiry: true, IsMixed: true, ForEmployee: Send),
        ]),
        new("safety", "İş sağlığı ve güvenliği",
        [
            new("safety_training", "İSG eğitim belgesi", Always, HasExpiry: true, ForEmployee: View),
            new("protective_equipment", "Koruyucu donanım teslim tutanağı", ForEmployee: View),
            new("safety_instruction", "İSG talimatı ya da bilgilendirme yazısı", ForEmployee: View),
            new("work_accident", "İş kazası ya da meslek hastalığı kaydı"),
        ]),
        new("pay_and_leave", "Ücret ve izin",
        [
            new("pay_slip", "İmzalı ücret pusulası"),
            new("leave_form", "İzin formu", ForEmployee: View),
            new("wage_attachment", "İcra yazısı"),
            new("wage_deduction", "Avans ya da kesinti belgesi"),
        ]),
        new("records", "Tutanak ve yazışma",
        [
            new("equipment_handover", "Zimmet tutanağı", ForEmployee: View),
            new("incident_report", "Tutanak"),
            new("warning_letter", "Uyarı ya da savunma yazısı"),
        ]),
        new("termination", "İşten ayrılış",
        [
            new("sgk_exit", "SGK işten ayrılış bildirgesi", AfterTermination),
            new("termination_notice", "Fesih bildirimi ya da istifa dilekçesi"),
            new("release", "İbraname"),
            new("severance_statement", "Kıdem ve ihbar tazminatı hesabı"),
            new("service_certificate", "Çalışma belgesi"),
        ]),
        new("other", "Diğer",
        [
            new("other", "Diğer belge", HasExpiry: true, IsMixed: true, ForEmployee: Send),
        ]),
    ];

    private static readonly Dictionary<string, DocumentType> ByCode =
        Categories.SelectMany(c => c.Types).ToDictionary(t => t.Code, StringComparer.Ordinal);

    /// <summary>
    /// Kişinin sağlığını yalnız varlığıyla bile anlatan türler. Herkesten istenen sağlık raporu böyle değildir. Sağlık
    /// kategorisine eklenen yeni tür, zorunlu değilse kendiliğinden buraya girer.
    /// </summary>
    private static readonly HashSet<string> HealthRevealing =
    [
        .. Categories.Single(c => c.Code == "health").Types.Where(t => t.Requirement == Optional).Select(t => t.Code),
        "work_accident",
    ];

    public static DocumentType? Find(string? code) => code is null ? null : ByCode.GetValueOrDefault(code);

    /// <summary>Türün adı, Ekipzen'in dışına çıkan bir metinde kişinin adının yanına yazılamaz.</summary>
    public static bool RevealsHealth(string code) => HealthRevealing.Contains(code);
}
