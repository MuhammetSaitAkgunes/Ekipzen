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
        metin.ToWhatsApp(Numara, hasEmail: true).Should().Be(
            ($"https://wa.me/{Numara}?text={Uri.EscapeDataString(metin.Full)}", 0), "kısa metin iki yoldan da aynı gider");
        metin.ToString().Should().NotContain("Uydurma");
    }

    [Fact]
    public void BeklenmeyenBolum_Yazilmaz()
    {
        Metin(eksik: [Belge(1, "identity_card")]).Full.Should().NotContain("Kapatılacak").And.NotContain("Süresi dolan");
        Metin(aylar: [new(Kasim, false)]).Full.Should().Contain("Kapatılacak ay: Kasım 2026").And.NotContain("belgeler");
    }

    /// <summary>Engelli raporunun varlığı bile sağlık bilgisidir; herkesten istenen sağlık raporu ve öteki belgeler adıyla yazılır.</summary>
    [Fact]
    public void SagligiAnlatanBelgeninAdi_Yazilmaz()
    {
        var turler = DocumentCatalog.Categories.SelectMany(k => k.Types).ToList();
        turler.Where(t => DocumentCatalog.RevealsHealth(t.Code)).Select(t => t.Code)
            .Should().BeEquivalentTo("sick_leave_report", "disability_report", "other_health", "work_accident");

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

    /// <summary>Üç yüz kişilik listenin bağlantısı da sınırda kalır, taşan belge sayısıyla söylenir, e-posta tamdır.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    [InlineData(20)]
    [InlineData(300)]
    public void UzunListe_WhatsAppSondanKisalir_KacBelgeKaldigiSoylenir(int kisi)
    {
        var eksik = Enumerable.Range(1, kisi).SelectMany(no => new[] { Belge(no, "identity_card"), Belge(no, "sgk_entry") }).ToList();
        var metin = Metin(aylar: [new(Kasim, false)], eksik: eksik);

        var (baglanti, tasan) = metin.ToWhatsApp(Numara, hasEmail: true);

        baglanti.Length.Should().BeLessThanOrEqualTo(ReminderText.MaximumLinkLength);
        var acilan = Ac(baglanti);
        var yazilan = KisiSatiri().Count(acilan);
        (yazilan * 2 + tasan).Should().Be(eksik.Count, "her belge ya yazılıdır ya sayılır");
        KisiSatiri().Count(metin.Full).Should().Be(kisi);
        acilan.Should().StartWith("Merhaba,\n\nÇınar Ltd.").And.Contain("Kapatılacak ay: Kasım 2026").And.Contain(Adres).And.EndWith("Mali müşaviriniz\n");
        if (tasan == 0)
        {
            acilan.Should().Be(metin.Full);
        }
        else
        {
            acilan.Should().Contain($"\nve {tasan} belge daha. Tam liste e-postada ve Ekipzen'de.\n");
            yazilan.Should().BeGreaterThan(5, "sığdığı kadarı yazılmalı");
        }
    }

    [Fact]
    public void EpostaGitmiyorsa_KisaMetinOnuGostermez()
    {
        var metin = Metin(eksik: [.. Enumerable.Range(1, 100).Select(no => Belge(no, "identity_card"))]);

        Ac(metin.ToWhatsApp(Numara, hasEmail: false).Link).Should().Contain("Tam liste Ekipzen'de.").And.NotContain("e-posta");
    }

    /// <summary>Adların en uzunu ve kapanmamış yedi yıl da bağlantıyı taşırmaz.</summary>
    [Fact]
    public void EnUzunAdlarVeAylar_SiniriAsmaz()
    {
        var aylar = Enumerable.Range(0, 84).Select(no => new AwaitedMonth(new DateOnly(2025, 1, 1).AddMonths(no), IsReopened: true)).ToList();
        var metin = new ReminderText(
            new PendingWork(aylar, [], [new(1, new string('ş', 200), "identity_card")], []), new string('ş', 200), new string('ğ', 128), Adres);

        var (baglanti, tasan) = metin.ToWhatsApp(Numara, hasEmail: true);

        baglanti.Length.Should().BeLessThanOrEqualTo(ReminderText.MaximumLinkLength);
        tasan.Should().Be(1);
        Ac(baglanti).Should().Contain(" ve 78 ay daha").And.Contain("ve 1 belge daha");
        metin.Full.Should().Contain("Aralık 2031 (yeniden açıldı)\n");
    }

    /// <summary>Adın içindeki satır sonu, metne müşavirin yazmadığı bir satır ekleyemez.</summary>
    [Fact]
    public void AddakiSatirSonu_YeniSatirAcmaz()
    {
        var metin = new ReminderText(
            new PendingWork([new(Kasim, false)], [], [new(1, "Uydurma\nKişi", "identity_card")], []), "Çınar\r\nLtd.", "Mehmet\nKaya", Adres);

        metin.Full.Should().Contain("Çınar Ltd. için").And.Contain("- Uydurma Kişi: ").And.Contain("\nMehmet Kaya\n");
    }

    private static ReminderText Metin(
        IReadOnlyList<AwaitedMonth>? aylar = null, IReadOnlyList<PendingDocument>? dolan = null, IReadOnlyList<PendingDocument>? eksik = null) =>
        new(new PendingWork(aylar ?? [], dolan ?? [], eksik ?? [], []), "Çınar Ltd.", "Mehmet Kaya", Adres);

    private static PendingDocument Belge(int kisi, string tur, DateOnly? sonTarih = null) => new(kisi, $"Uydurma Kişi{kisi}", tur, sonTarih);

    private static string Ac(string baglanti) => Uri.UnescapeDataString(baglanti.Split("?text=")[1]);

    [GeneratedRegex("^- Uydurma Kişi", RegexOptions.Multiline)]
    private static partial Regex KisiSatiri();
}
