using Ekipzen.Application.Features.Retention;
using Ekipzen.Domain.Documents;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Saklama;

/// <summary>Belgenin ne zamana kadar saklanacağı: firmanın süresi ile türün yasal alt sınırından uzun olanı.</summary>
public sealed class SaklamaTakvimiTests
{
    private const int Varsayilan = RetentionSetting.DefaultYears;
    private static readonly DateOnly Bugun = new(2026, 12, 30);
    private static readonly RetentionSchedule Takvim = RetentionSchedule.Official;

    /// <summary>
    /// Resmî bir alt sınırı bulunamayan türler; bunlarda yalnız firmanın süresi geçerlidir. Yeni tür bu testi kırar: ya bir alt
    /// sınırın türlerine ya da buraya yazılır, unutulamaz.
    /// </summary>
    private static readonly string[] AltSiniriBilinmeyen =
    [
        "residence_record", "family_register", "photo", "diploma", "vocational_certificate", "criminal_record", "military_status",
        "driving_license", "job_application", "privacy_notice", "explicit_consent", "job_description", "family_status",
        "equipment_handover", "incident_report", "warning_letter", "other",
    ];

    [Fact]
    public void HerTurunAltSiniri_YaVardirYaOlmadigiYazilidir()
    {
        var turler = DocumentCatalog.Categories.SelectMany(k => k.Types).Select(t => t.Code).ToList();

        turler.Where(tur => Takvim.MinimumFor(tur, Bugun) is null).Should().BeEquivalentTo(AltSiniriBilinmeyen);
        Takvim.Minimums.SelectMany(m => m.Types).Should().BeSubsetOf(turler);
    }

    /// <summary>Süre dolduğu gün belge hâlâ saklanır, ertesi gün listelenir.</summary>
    [Theory]
    [InlineData("photo", "2021-12-29", 5, "2026-12-29", true)]
    [InlineData("photo", "2021-12-30", 5, "2026-12-30", false)]
    [InlineData("photo", "2024-02-29", 1, "2025-02-28", true)]
    [InlineData("employment_contract", "2016-01-01", 5, "2026-12-31", false)]
    [InlineData("employment_contract", "2015-12-31", 5, "2025-12-31", true)]
    [InlineData("employment_contract", "2010-06-30", 20, "2030-06-30", false)]
    [InlineData("release", "2015-12-15", 5, "2026-12-31", false)]
    [InlineData("release", "2014-12-15", 5, "2025-12-31", true)]
    [InlineData("health_report", "2011-12-30", 5, "2026-12-30", false)]
    [InlineData("health_report", "2011-12-29", 5, "2026-12-29", true)]
    [InlineData("health_report", "2000-06-30", 40, "2040-06-30", false)]
    public void SonGun_FirmaninSuresiIleAltSinirdanUzunOlanidir(string tur, string ayrilis, int yil, string sonGun, bool doldu)
    {
        var gun = DateOnly.Parse(ayrilis);

        Takvim.KeptUntil(tur, gun, yil, Bugun).Should().Be(DateOnly.Parse(sonGun));
        Takvim.IsOver(tur, gun, yil, Bugun).Should().Be(doldu);
    }

    /// <summary>Kanun belgenin yılından sayar: aralıkta ayrılanın çıkış evrakı ertesi yıl yazılmış olabilir, hepsi bir yıl daha bekler.</summary>
    [Fact]
    public void AyrilisEvraki_ErtesiYilYazilmisGibiBekler()
    {
        var ayrilis = new DateOnly(2015, 12, 15);

        DocumentCatalog.Categories.SelectMany(k => k.Types).Where(t => Takvim.KeptUntil(t.Code, ayrilis, Varsayilan, Bugun) == new DateOnly(2026, 12, 31))
            .Select(t => t.Code).Should().BeEquivalentTo("sgk_exit", "termination_notice", "release", "severance_statement", "service_certificate");
    }

    /// <summary>Yeni kural yeni satırdır: yürürlüğe girdiği güne kadar eskisi geçerlidir.</summary>
    [Fact]
    public void AltSinirDegisince_YururlugeGirdigiGundenItibarenYenisiGecerlidir()
    {
        var takvim = new RetentionSchedule([Sinir(10, "2008-10-01"), Sinir(12, "2027-01-01")]);
        var ayrilis = new DateOnly(2015, 6, 30);

        takvim.KeptUntil("photo", ayrilis, Varsayilan, new DateOnly(2026, 12, 31)).Should().Be(new DateOnly(2025, 6, 30));
        takvim.KeptUntil("photo", ayrilis, Varsayilan, new DateOnly(2027, 1, 1)).Should().Be(new DateOnly(2027, 6, 30));
        takvim.MinimumFor("photo", new DateOnly(2008, 9, 30)).Should().BeNull();
        takvim.MinimumFor("diploma", Bugun).Should().BeNull();
    }

    [Fact]
    public void AyniTurunAyniGundeIkiAltSiniri_Olamaz()
    {
        var kur = () => new RetentionSchedule([Sinir(10, "2008-10-01"), Sinir(15, "2008-10-01")]);

        kur.Should().Throw<ArgumentException>();
    }

    /// <summary>Kaynağı ve okunduğu gün yazılmamış sınır, sonradan doğrulanamaz.</summary>
    [Fact]
    public void HerAltSinirin_ResmiKaynagiVeOkunduguGunVardir() => Takvim.Minimums.Should().AllSatisfy(m =>
    {
        m.Years.Should().BeInRange(RetentionSetting.MinYears, RetentionSetting.MaxYears);
        m.CheckedOn.Should().BeOnOrAfter(new DateOnly(2026, 12, 30));
        m.Sources.Should().NotBeEmpty().And.OnlyContain(k => k.PublishedOn <= m.CheckedOn);
        m.Sources.Select(k => new Uri(k.Url).Host).Should().OnlyContain(h => h.EndsWith(".gov.tr"));
    });

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(40, true)]
    [InlineData(41, false)]
    public void FirmaninSuresi_BirIleKirkYilArasindadir(int yil, bool gecerli) =>
        new SaveRetentionSettingCommandValidator().Validate(new SaveRetentionSettingCommand(yil, null)).IsValid.Should().Be(gecerli);

    /// <summary>Geri gelmeyeceği uyarısı ayrıca onaylanmadan ya da hiçbir belge seçilmeden silme istenemez.</summary>
    [Fact]
    public void SilmeIstegi_BelgeVeIkinciOnayIster()
    {
        var belge = new SeenDocument(1, [1]);
        var tam = new EraseDocumentsCommand(1, [belge], [], ConfirmedPermanent: true);

        Gecerli(tam).Should().BeTrue();
        Gecerli(tam with { Documents = [], Submissions = [new SeenSubmission(7, ExpiredDocumentState.SubmissionPending)] }).Should().BeTrue();
        Gecerli(tam with { ConfirmedPermanent = false }).Should().BeFalse();
        Gecerli(tam with { Documents = [] }).Should().BeFalse();
        Gecerli(tam with { Documents = null! }).Should().BeFalse();
        Gecerli(tam with { Submissions = null! }).Should().BeFalse();
        Gecerli(tam with { Documents = [null!] }).Should().BeFalse();
        Gecerli(tam with { Documents = [belge with { Version = null! }] }).Should().BeFalse();
        Gecerli(tam with { Submissions = [null!] }).Should().BeFalse();
        Gecerli(tam with { Documents = [.. Enumerable.Range(1, EraseDocumentsCommandValidator.MaxDocuments + 1).Select(id => belge with { Id = id })] })
            .Should().BeFalse();

        static bool Gecerli(EraseDocumentsCommand istek) => new EraseDocumentsCommandValidator().Validate(istek).IsValid;
    }

    private static RetentionMinimum Sinir(int yil, string gun) => new()
    {
        Years = yil, Start = RetentionStart.LeavingDay, From = DateOnly.Parse(gun), CheckedOn = Bugun, Sources = [], Types = ["photo"],
    };
}
