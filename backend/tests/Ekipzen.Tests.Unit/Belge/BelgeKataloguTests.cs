using Ekipzen.Domain.Documents;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Belge;

public sealed class BelgeKataloguTests
{
    /// <summary>
    /// Bu kodlar kayıtlarda durur: çıkarılan ya da değişen kodun belgeleri ekrandan kaybolur. Yeni tür
    /// yayımlanınca kodu buraya eklenir.
    /// </summary>
    private static readonly string[] YayimlananKodlar =
    [
        "identity_card", "residence_record", "family_register", "photo", "diploma", "vocational_certificate",
        "criminal_record", "military_status", "driving_license", "work_permit", "job_application",
        "employment_contract", "sgk_entry", "privacy_notice", "explicit_consent", "contract_amendment",
        "job_description", "overtime_consent", "family_status",
        "health_report", "sick_leave_report", "disability_report", "other_health",
        "safety_training", "protective_equipment", "safety_instruction", "work_accident",
        "pay_slip", "leave_form", "wage_attachment", "wage_deduction",
        "equipment_handover", "incident_report", "warning_letter",
        "sgk_exit", "termination_notice", "release", "severance_statement", "service_certificate",
        "other",
    ];

    private static readonly List<DocumentType> Turler = [.. DocumentCatalog.Categories.SelectMany(k => k.Types)];

    [Fact]
    public void YayimlananKod_Kaybolmaz() => Turler.Select(t => t.Code).Should().Contain(YayimlananKodlar);

    [Fact]
    public void KodVeAd_TekVeDolu()
    {
        Turler.Select(t => t.Code).Should().OnlyHaveUniqueItems().And.AllSatisfy(k => k.Should().MatchRegex("^[a-z_]{1,64}$"));
        Turler.Select(t => t.Name).Should().OnlyHaveUniqueItems().And.NotContain(ad => string.IsNullOrWhiteSpace(ad));
        DocumentCatalog.Categories.Select(k => k.Code).Should().OnlyHaveUniqueItems();
    }

    /// <summary>
    /// Çalışanın gördüğü ve gönderdiği türler sabit listedir: yeni tür kapalı doğar, açmak bilinçli bir karardır. Ücret
    /// yazanlar, icra, tutanak ve ayrılış evrakı kapalıdır; karışık türler gönderilir ama firmanın eklediği görünmez.
    /// </summary>
    [Fact]
    public void CalisanaAcikTurler_YalnizBunlardir()
    {
        string[] gonderir =
        [
            "identity_card", "residence_record", "family_register", "photo", "diploma", "vocational_certificate",
            "criminal_record", "military_status", "driving_license", "work_permit", "family_status",
            "health_report", "sick_leave_report", "disability_report",
        ];

        Turler.Where(t => t.EmployeeCanSend).Select(t => t.Code).Should().BeEquivalentTo([.. gonderir, "other_health", "other"]);
        Turler.Where(t => t.EmployeeCanView).Select(t => t.Code).Should().BeEquivalentTo(
        [
            .. gonderir, "sgk_entry", "privacy_notice", "explicit_consent", "job_description", "overtime_consent",
            "safety_training", "protective_equipment", "safety_instruction", "leave_form", "equipment_handover",
        ]);
    }

    [Fact]
    public void Tur_KoduylaBulunur()
    {
        DocumentCatalog.Find("health_report").Should().BeEquivalentTo(
            new { Requirement = DocumentRequirement.Always, HasExpiry = true });
        DocumentCatalog.Find("HEALTH_REPORT").Should().BeNull();
        DocumentCatalog.Find(null).Should().BeNull();
    }
}
