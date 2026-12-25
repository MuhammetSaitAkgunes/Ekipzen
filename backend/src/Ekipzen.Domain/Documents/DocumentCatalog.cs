using static Ekipzen.Domain.Documents.DocumentRequirement;

namespace Ekipzen.Domain.Documents;

/// <summary>
/// Özlük dosyasının kategorileri ve belge türleri, ekrandaki sırasıyla. Tür eklemek, adını, zorunluluğunu ya da
/// kategorisini değiştirmek yalnız buraya bir satırdır; veritabanı ve ekran değişmez.
/// </summary>
/// <remarks>
/// İş Kanunu'nun 75. maddesi belgeleri tek tek saymaz. Zorunlu işaretliler, bir kanunun her çalışan için
/// istediği ya da ispatını işverene bıraktığı belgelerdir; yaygın ama kişiye ve işe bağlı olanlar isteğe bağlıdır.
/// </remarks>
public static class DocumentCatalog
{
    public static IReadOnlyList<DocumentCategory> Categories { get; } =
    [
        new("identity", "Kimlik ve işe başvuru",
        [
            new("identity_card", "Kimlik fotokopisi", Always),
            new("residence_record", "Yerleşim yeri belgesi (ikametgâh)"),
            new("family_register", "Nüfus kayıt örneği"),
            new("photo", "Vesikalık fotoğraf"),
            new("diploma", "Diploma ya da öğrenim belgesi"),
            new("vocational_certificate", "Mesleki yeterlilik ya da ustalık belgesi", HasExpiry: true),
            new("criminal_record", "Adli sicil kaydı"),
            new("military_status", "Askerlik durum belgesi", HasExpiry: true),
            new("driving_license", "Sürücü belgesi", HasExpiry: true),
            new("work_permit", "Çalışma izni (yabancı personel)", HasExpiry: true),
            new("job_application", "İş başvuru formu ya da özgeçmiş"),
        ]),
        new("employment", "Sözleşme ve SGK",
        [
            new("employment_contract", "İş sözleşmesi", Always, HasExpiry: true),
            new("sgk_entry", "SGK işe giriş bildirgesi", Always),
            new("privacy_notice", "KVKK aydınlatma metni", Always),
            new("explicit_consent", "Açık rıza beyanı"),
            new("contract_amendment", "Ek sözleşme ya da görev değişikliği"),
            new("job_description", "Görev tanımı"),
            new("overtime_consent", "Fazla çalışma onayı"),
            new("family_status", "Aile durumu bildirimi"),
        ]),
        new("health", "Sağlık",
        [
            new("health_report", "Sağlık raporu (işe giriş ve periyodik)", Always, HasExpiry: true),
            new("sick_leave_report", "İstirahat raporu"),
            new("disability_report", "Engelli sağlık kurulu raporu", HasExpiry: true),
            new("other_health", "Diğer sağlık belgesi", HasExpiry: true, IsMixed: true),
        ]),
        new("safety", "İş sağlığı ve güvenliği",
        [
            new("safety_training", "İSG eğitim belgesi", Always, HasExpiry: true),
            new("protective_equipment", "Koruyucu donanım teslim tutanağı"),
            new("safety_instruction", "İSG talimatı ya da bilgilendirme yazısı"),
            new("work_accident", "İş kazası ya da meslek hastalığı kaydı"),
        ]),
        new("pay_and_leave", "Ücret ve izin",
        [
            new("pay_slip", "İmzalı ücret pusulası"),
            new("leave_form", "İzin formu"),
            new("wage_attachment", "İcra yazısı"),
            new("wage_deduction", "Avans ya da kesinti belgesi"),
        ]),
        new("records", "Tutanak ve yazışma",
        [
            new("equipment_handover", "Zimmet tutanağı"),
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
            new("other", "Diğer belge", HasExpiry: true, IsMixed: true),
        ]),
    ];

    private static readonly Dictionary<string, DocumentType> ByCode =
        Categories.SelectMany(c => c.Types).ToDictionary(t => t.Code, StringComparer.Ordinal);

    public static DocumentType? Find(string? code) => code is null ? null : ByCode.GetValueOrDefault(code);
}
