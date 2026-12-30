using Ekipzen.Domain.Payroll.Statutory;

namespace Ekipzen.Domain.Documents;

/// <remarks>
/// Yeni sınır eklemek ya da değiştirmek: resmî metni okuyun, yürürlüğe girdiği günle yeni satır yazın, kaynağını ve okuduğunuz
/// günü ekleyin; eski satırı düzeltmeyin. Ürünün kuralıdır, hukuki görüş değildir.
/// </remarks>
public sealed partial class RetentionSchedule
{
    private static readonly DateOnly OfficialCheckedOn = new(2026, 12, 30);

    private static readonly StatutorySource SocialSecurityLaw = new(
        "5510 sayılı Kanun md. 86/2 (işyeri defter, kayıt ve belgeleri: ilgili yılı izleyen yıl başından on yıl), Anayasa Mahkemesi'nin 25.12.2024 tarihli ve K. 2024/231 sayılı kararındaki metin",
        new DateOnly(2025, 3, 13),
        "https://normkararlarbilgibankasi.anayasa.gov.tr/Dosyalar/Kararlar/KararPDF/2024-231-nrm.pdf");

    private static readonly StatutorySource SocialSecurityRegulation = new(
        "Sosyal Sigorta İşlemleri Yönetmeliği, işyeri kayıtlarının ibrazı ve eksik çalışmaya ilişkin belgeler",
        new DateOnly(2010, 5, 12),
        "https://www.mevzuat.gov.tr/File/GeneratePdf?mevzuatNo=13973&mevzuatTur=KurumVeKurulusYonetmeligi&mevzuatTertip=5");

    private static readonly StatutorySource SafetyTrainingRegulation = new(
        "Çalışanların İş Sağlığı ve Güvenliği Eğitimlerinin Usul ve Esasları Hakkında Yönetmelik md. 7, 17 ve 24 (eğitim belgesi özlük dosyasında saklanır), Resmî Gazete 33212",
        new DateOnly(2026, 4, 2),
        "https://www.resmigazete.gov.tr/eskiler/2026/04/20260402-2.htm");

    private static readonly StatutorySource SafetyServicesRegulation = new(
        "İş Sağlığı ve Güvenliği Hizmetleri Yönetmeliği md. 7/1-b (kişisel sağlık dosyası: ayrılıştan itibaren en az 15 yıl), Resmî Gazete 28512",
        new DateOnly(2012, 12, 29),
        "https://www.mevzuat.gov.tr/File/GeneratePdf?mevzuatNo=16924&mevzuatTur=KurumVeKurulusYonetmeligi&mevzuatTertip=5");

    /// <summary>
    /// SGK'nın isteyebileceği evrak ve işverenin tutmak zorunda olduğu özlük kaydı. Kanun süreyi belgenin yılından sayar; belgenin
    /// yılı bilinmediği için çalışırken düzenlenenlerde olabilecek en geç yıl, ayrılış yılı alınır.
    /// </summary>
    private static readonly RetentionMinimum WorkplaceRecords = new()
    {
        Years = 10,
        Start = RetentionStart.NextCalendarYear,
        From = new DateOnly(2008, 10, 1),
        CheckedOn = OfficialCheckedOn,
        Sources = [SocialSecurityLaw, SocialSecurityRegulation, SafetyTrainingRegulation],
        Types =
        [
            "identity_card", "work_permit",
            "employment_contract", "sgk_entry", "contract_amendment", "overtime_consent",
            "sick_leave_report",
            "safety_training", "protective_equipment", "safety_instruction",
            "pay_slip", "leave_form", "wage_attachment", "wage_deduction",
        ],
    };

    /// <summary>
    /// Ayrılış evrakı ertesi yılın belgesi olabilir: ibraname, sözleşme bittikten en az bir ay sonra yazılır (6098 sayılı Kanun
    /// md. 420), çıkış bildirgesi ve tazminat hesabı da yılı aşabilir. Kanunun 10 yılına bu yüzden bir yıl eklenir.
    /// </summary>
    private static readonly RetentionMinimum LeavingRecords = WorkplaceRecords with
    {
        Years = 11,
        Types = ["sgk_exit", "termination_notice", "release", "severance_statement", "service_certificate"],
    };

    /// <summary>
    /// Kişisel sağlık dosyası. İş kazası ile meslek hastalığı kaydı tek türdür; ayrılamadığı için uzun olan süre alınır.
    /// Kanserojen, asbest ve bazı biyolojik etkenlerle çalışanda süre 40 yıla çıkar; Ekipzen bunu bilmez, firma kendi süresini yazar.
    /// </summary>
    private static readonly RetentionMinimum HealthFile = new()
    {
        Years = 15,
        Start = RetentionStart.LeavingDay,
        From = new DateOnly(2012, 12, 29),
        CheckedOn = OfficialCheckedOn,
        Sources = [SafetyServicesRegulation],
        Types = ["health_report", "disability_report", "other_health", "work_accident"],
    };

    public static RetentionSchedule Official { get; } = new([WorkplaceRecords, LeavingRecords, HealthFile]);
}
