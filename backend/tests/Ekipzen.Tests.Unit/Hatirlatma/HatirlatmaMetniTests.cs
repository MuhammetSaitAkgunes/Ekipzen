using System.Text.RegularExpressions;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Documents;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Hatirlatma;

/// <summary>Firmaya giden metin. Kişiler, firma ve numara uydurmadır.</summary>
public sealed partial class HatirlatmaMetniTests
{
    private const string Numara = "905320000001";
    private const string Adres = "https://ekipzen.test/app/f/12";

    /// <summary>Çalışan herkesten beklenen belgeler.</summary>
    private static readonly string[] Zorunlular =
        [.. DocumentCatalog.Categories.SelectMany(k => k.Types).Where(t => t.Requirement == DocumentRequirement.Always).Select(t => t.Code)];

    private static readonly DateOnly Kasim = new(2026, 11, 1);

    [Fact]
    public void Metin_BeklenenHerSeyiAdiylaListeler()
    {
        var metin = Metin(
            aylar: [new(new DateOnly(2026, 10, 1), IsReopened: true), new(Kasim, IsReopened: false)],
            dolan: [Belge(1, "driving_license", new DateOnly(2026, 12, 3))],
            eksik: [Belge(2, "identity_card"), Belge(2, "employment_contract"), Belge(3, "sgk_entry")]);

        metin.Full.Should().Be(
            """
            Merhaba,

            Çınar Ltd. için Ekipzen'de tamamlanması beklenenler:

            Kapatılacak ay: Ekim 2026 (yeniden açıldı), Kasım 2026

            Süresi dolan belgeler:
            - Uydurma Kişi1: Sürücü belgesi (son tarihi 3.12.2026)

            Eksik belgeler:
            - Uydurma Kişi2: Kimlik fotokopisi, İş sözleşmesi
            - Uydurma Kişi3: SGK işe giriş bildirgesi

            Tamamlamak için giriş yapın:
            https://ekipzen.test/app/f/12

            Mehmet Kaya
            Mali müşaviriniz

            """.ReplaceLineEndings("\n"));
        metin.ToWhatsApp(Numara).Should().Be(new WhatsAppMessage(Numara, metin.Full, Omitted: 0), "kısa metin iki yoldan da aynı gider");
        metin.ToWhatsApp(Numara).Link.Should().Be($"https://wa.me/{Numara}?text={Uri.EscapeDataString(metin.Full)}");
        metin.ToString().Should().NotContain("Uydurma");
    }

    [Fact]
    public void BeklenmeyenBolum_Yazilmaz()
    {
        Metin(eksik: [Belge(1, "identity_card")]).Full.Should().NotContain("Kapatılacak").And.NotContain("Süresi dolan");
        Metin(aylar: [new(Kasim, false)]).Full.Should().Contain("Kapatılacak ay: Kasım 2026").And.NotContain("belgeler");
    }

    /// <summary>
    /// Engelli raporunun varlığı bile sağlık bilgisidir; herkesten istenen sağlık raporu ve öteki belgeler adıyla yazılır. Yeni bir
    /// tür bu testi kırar: adı, firmanın dışına çıkan metinde kişinin yanına yazılabiliyorsa buradaki listeye eklenir, sağlığını
    /// anlatıyorsa <see cref="DocumentCatalog.RevealsHealth"/> onu da gizlemeli.
    /// </summary>
    [Fact]
    public void SagligiAnlatanBelgeninAdi_Yazilmaz()
    {
        var turler = DocumentCatalog.Categories.SelectMany(k => k.Types).ToList();
        turler.Where(t => DocumentCatalog.RevealsHealth(t.Code)).Select(t => t.Code)
            .Should().BeEquivalentTo("sick_leave_report", "disability_report", "other_health", "work_accident");
        turler.Where(t => !DocumentCatalog.RevealsHealth(t.Code)).Select(t => t.Code).Should().BeEquivalentTo(
            "identity_card", "residence_record", "family_register", "photo", "diploma", "vocational_certificate",
            "criminal_record", "military_status", "driving_license", "work_permit", "job_application", "employment_contract",
            "sgk_entry", "privacy_notice", "explicit_consent", "contract_amendment", "job_description", "overtime_consent",
            "family_status", "health_report", "safety_training", "protective_equipment", "safety_instruction", "pay_slip",
            "leave_form", "wage_attachment", "wage_deduction", "equipment_handover", "incident_report", "warning_letter",
            "sgk_exit", "termination_notice", "release", "severance_statement", "service_certificate", "other");

        foreach (var tur in turler)
        {
            var metin = Metin(dolan: [Belge(1, tur.Code, Kasim)]).Full;
            if (DocumentCatalog.RevealsHealth(tur.Code))
            {
                metin.Should().Contain("Uydurma Kişi1: adı burada yazılmayan bir belge (son tarihi 1.11.2026)").And.NotContain(tur.Name);
            }
            else
            {
                metin.Should().Contain($"Uydurma Kişi1: {tur.Name} (son tarihi 1.11.2026)");
            }
        }
    }

    /// <summary>Katalogdan kalkmış bir kod metne olduğu gibi düşmez.</summary>
    [Fact]
    public void TaninmayanTur_KoduylaYazilmaz() =>
        Metin(eksik: [Belge(1, "eski_kod")]).Full.Should().NotContain("eski_kod").And.Contain("adı burada yazılmayan");

    /// <summary>Eksiği aynı olanlar tek satırdadır. Son tarihi farklı olan ayrı yazılır, tarih kaybolmaz.</summary>
    [Fact]
    public void BeklenenleriAyniOlanlar_TekSatirdaToplanir()
    {
        var metin = Metin(
            dolan: [Belge(1, "work_permit", Kasim), Belge(2, "work_permit", Kasim.AddDays(1)), Belge(3, "work_permit", Kasim)],
            eksik: [Belge(1, "identity_card"), Belge(1, "sgk_entry"), Belge(2, "identity_card"), Belge(3, "identity_card"), Belge(3, "sgk_entry")]);

        metin.Full.Should().Contain(
            """
            Süresi dolan belgeler:
            - Uydurma Kişi1, Uydurma Kişi3: Çalışma izni (yabancı personel) (son tarihi 1.11.2026)
            - Uydurma Kişi2: Çalışma izni (yabancı personel) (son tarihi 2.11.2026)

            Eksik belgeler:
            - Uydurma Kişi1, Uydurma Kişi3: Kimlik fotokopisi, SGK işe giriş bildirgesi
            - Uydurma Kişi2: Kimlik fotokopisi

            """.ReplaceLineEndings("\n"));
    }

    /// <summary>Kişiler adıyla değil kendisiyle ayrılır: adaşların eksikleri tek kişiye yazılmaz.</summary>
    [Fact]
    public void AdasKisiler_AyriSatirdaYazilir()
    {
        var metin = Metin(eksik: [new(1, "Uydurma Adaş", "identity_card"), new(2, "Uydurma Adaş", "sgk_entry")]);

        metin.Full.Should().Contain("- Uydurma Adaş: Kimlik fotokopisi\n- Uydurma Adaş: SGK işe giriş bildirgesi\n");
    }

    /// <summary>
    /// Bağlantı sınırda kalır, taşan belge sayısıyla söylenir, e-posta tamdır. Yeni aktarılmış firmada herkesin eksiği aynıdır:
    /// otuz kişi altışar belgesiyle sığar.
    /// </summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(30, true)]
    [InlineData(60, false)]
    [InlineData(300, false)]
    public void UzunListe_WhatsAppKisalir_KacBelgeKaldigiSoylenir(int kisi, bool sigar)
    {
        var eksik = Enumerable.Range(1, kisi).SelectMany(no => Zorunlular.Select(tur => Belge(no, tur))).ToList();
        var metin = Metin(aylar: [new(Kasim, false)], eksik: eksik);

        var (baglanti, tasan) = Kisalt(metin);

        baglanti.Length.Should().BeLessThanOrEqualTo(ReminderText.MaximumLinkLength);
        var acilan = Ac(baglanti);
        KisiAdi().Count(metin.Full).Should().Be(kisi);
        (KisiAdi().Count(acilan) * Zorunlular.Length + tasan).Should().Be(eksik.Count, "her belge ya yazılıdır ya sayılır");
        acilan.Should().StartWith("Merhaba,\n\nÇınar Ltd.").And.Contain("Kapatılacak ay: Kasım 2026").And.Contain(Adres).And.EndWith("Mali müşaviriniz\n");
        if (sigar)
        {
            acilan.Should().Be(metin.Full);
        }
        else
        {
            acilan.Should().Contain($"\nve {tasan} belge daha. Tam liste Ekipzen'de.\n");
            KisiAdi().Count(acilan).Should().BeGreaterThan(30, "satır bölünür, sığan herkes yazılır");
        }
    }

    /// <summary>İlk satır sığmayınca sonrakiler yine yazılır.</summary>
    [Fact]
    public void SigmayanSatir_Atlanir()
    {
        var metin = Metin(eksik: [.. Enumerable.Repeat(Belge(1, "residence_record"), 60), Belge(2, "identity_card"), Belge(3, "photo")]);

        var (baglanti, tasan) = Kisalt(metin);

        tasan.Should().Be(60);
        Ac(baglanti).Should().Contain("- Uydurma Kişi2: Kimlik fotokopisi\n- Uydurma Kişi3: ").And.NotContain("Kişi1");
    }

    /// <summary>Tek bir kişinin belgeleri bile sığmıyorsa sığanları yazılır; metin yalnız sayıdan ibaret kalmaz.</summary>
    [Fact]
    public void TekKisininBelgeleriSigmazsa_SatiriBolunur()
    {
        var metin = Metin(eksik: [.. Enumerable.Repeat(Belge(1, "residence_record"), 60)]);

        var (baglanti, tasan) = Kisalt(metin);

        baglanti.Length.Should().BeLessThanOrEqualTo(ReminderText.MaximumLinkLength);
        tasan.Should().BeInRange(30, 59);
        Regex.Count(Ac(baglanti), "Yerleşim yeri belgesi").Should().Be(60 - tasan);
    }

    /// <summary>
    /// Kendiliğinden giden ileti müşavirin ağzından yazılmaz; hangilerinin gideceğini kimin seçtiğini söyler. Süresi yaklaşan belge
    /// kendi bölümündedir ve sağlığı anlatanın adı orada da yazılmaz.
    /// </summary>
    [Theory]
    [InlineData("Hangi hatırlatmaların gideceğini mali müşaviriniz seçer: Mehmet Kaya\n", "Mehmet Kaya")]
    [InlineData("Hangi hatırlatmaların gideceğini mali müşaviriniz seçer: Mehmet Kaya, Zeynep Ak\n", "Mehmet Kaya", "Zeynep Ak")]
    [InlineData("")]
    public void KendiligindenGiden_KendiniVeSeceniSoyler(string secen, params string[] musavirler)
    {
        var isler = new PendingWork([], [], [], [])
        {
            Approaching = [Belge(1, "work_permit", Kasim), Belge(1, "disability_report", Kasim)],
        };

        var metin = new ReminderText(isler, "Çınar Ltd.", new ReminderSignature(musavirler, IsAutomatic: true), Adres).Full;

        metin.Should().Contain(
                "\nSüresi yaklaşan belgeler:\n- Uydurma Kişi1: Çalışma izni (yabancı personel) (son tarihi 1.11.2026), adı burada yazılmayan bir belge")
            .And.EndWith($"{Adres}\n\nBu hatırlatmayı Ekipzen kendiliğinden gönderdi.\n{secen}");
    }

    /// <summary>Adların en uzunu ve kapanmamış yedi yıl da bağlantıyı taşırmaz.</summary>
    [Fact]
    public void EnUzunAdlarVeAylar_SiniriAsmaz()
    {
        var aylar = Enumerable.Range(0, 84).Select(no => new AwaitedMonth(new DateOnly(2025, 1, 1).AddMonths(no), IsReopened: true)).ToList();
        var metin = new ReminderText(
            new PendingWork(aylar, [], [new(1, new string('ş', 200), "identity_card")], []), new string('ş', 200), Imza(new string('ğ', 128)), Adres);

        var (baglanti, tasan) = Kisalt(metin);

        baglanti.Length.Should().BeLessThanOrEqualTo(ReminderText.MaximumLinkLength);
        tasan.Should().Be(0);
        Ac(baglanti).Should().Contain(" ve 78 ay daha").And.Contain($"- {new string('ş', 60)}…: Kimlik fotokopisi");
        metin.Full.Should().Contain("Aralık 2031 (yeniden açıldı)\n");
    }

    /// <summary>Metin kısalırken listedeki her uzun ad kısalır, yalnız ilk satırınki değil.</summary>
    [Fact]
    public void UzunAdliKisiler_ListedeKisalir()
    {
        var metin = Metin(eksik: [new(1, new string('ş', 200), "identity_card"), new(2, new string('ç', 200), "photo")]);

        var (baglanti, tasan) = Kisalt(metin);

        tasan.Should().Be(0);
        Ac(baglanti).Should().Contain($"- {new string('ş', 60)}…: ").And.Contain($"- {new string('ç', 60)}…: ");
    }

    /// <summary>Kısalan adın sonundaki emoji ortasından bölünmez.</summary>
    [Fact]
    public void KisalanAdda_EmojiBolunmez()
    {
        var metin = new ReminderText(
            new PendingWork([], [], [.. Enumerable.Range(1, 200).Select(no => Belge(no, "identity_card"))], []),
            new string('a', 59) + "🏭 Ltd.", Imza("Mehmet Kaya"), Adres);

        Ac(metin.ToWhatsApp(Numara).Link).Should().Contain(new string('a', 59) + "… için").And.NotContain("\uFFFD");
    }

    /// <summary>Adın içindeki satır sonu, metne müşavirin yazmadığı bir satır ekleyemez.</summary>
    [Fact]
    public void AddakiSatirSonu_YeniSatirAcmaz()
    {
        var metin = new ReminderText(
            new PendingWork([new(Kasim, false)], [], [new(1, "Uydurma\nKişi", "identity_card")], []), "Çınar\r\nLtd.", Imza("Mehmet\nKaya"), Adres);

        metin.Full.Should().Contain("Çınar Ltd. için").And.Contain("- Uydurma Kişi: ").And.Contain("\nMehmet Kaya\n");
    }

    private static ReminderText Metin(
        IReadOnlyList<AwaitedMonth>? aylar = null, IReadOnlyList<PendingDocument>? dolan = null, IReadOnlyList<PendingDocument>? eksik = null) =>
        new(new PendingWork(aylar ?? [], dolan ?? [], eksik ?? [], []), "Çınar Ltd.", Imza("Mehmet Kaya"), Adres);

    /// <summary>Elle gönderen müşavirin imzası.</summary>
    private static ReminderSignature Imza(string musavir) => new([musavir], IsAutomatic: false);

    private static (string Baglanti, int Tasan) Kisalt(ReminderText metin) =>
        metin.ToWhatsApp(Numara) is var mesaj ? (mesaj.Link, mesaj.Omitted) : default;

    private static PendingDocument Belge(int kisi, string tur, DateOnly? sonTarih = null) => new(kisi, $"Uydurma Kişi{kisi}", tur, sonTarih);

    private static string Ac(string baglanti) => Uri.UnescapeDataString(baglanti.Split("?text=")[1]);

    [GeneratedRegex("Uydurma Kişi")]
    private static partial Regex KisiAdi();
}
