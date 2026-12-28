using System.Globalization;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Personnel;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Izin;

public sealed class IzinHesabiTests
{
    /// <summary>4857 md. 53: bir yıldan beş yıla kadar (beş dahil) 14, beşten çok on beşten az 20, on beş ve üstü 26 gün.</summary>
    [Theory]
    [InlineData(1, 14)]
    [InlineData(5, 14)]
    [InlineData(6, 20)]
    [InlineData(14, 20)]
    [InlineData(15, 26)]
    [InlineData(30, 26)]
    public void HizmetYili_KanundakiGunuKazandirir(int yil, int gun) =>
        AnnualLeaveRules.DaysFor(Tarih("2026-06-01"), yil, birthDate: null).Should().Be(gun);

    /// <summary>On sekiz ve daha küçük, elli ve daha büyük yaştakine yirmi günden az verilemez.</summary>
    [Theory]
    [InlineData("2007-06-02", 20)]
    [InlineData("2007-06-01", 14)]
    [InlineData("1976-06-02", 14)]
    [InlineData("1976-06-01", 20)]
    public void YasaBagliAltSinir_KazanildigiGundekiYasaBakar(string dogum, int gun)
    {
        AnnualLeaveRules.DaysFor(Tarih("2026-06-01"), 1, Tarih(dogum)).Should().Be(gun);
        AnnualLeaveRules.DaysFor(Tarih("2026-06-01"), 15, Tarih(dogum)).Should().Be(26, "daha çoğunu azaltmaz");
    }

    [Fact]
    public void HerYilDonumunde_IzinKazanilir_OncesindeKazanilmaz()
    {
        var kisi = Kisi("2023-03-10");

        Hesap(kisi, "2024-03-09").Entries.Should().BeEmpty();
        Hesap(kisi, "2026-12-28").Entries.Select(e => (e.Date, e.Days, e.ServiceYear, e.Balance)).Should().Equal(
            (Tarih("2024-03-10"), 14, 1, 14), (Tarih("2025-03-10"), 14, 2, 28), (Tarih("2026-03-10"), 14, 3, 42));
    }

    [Theory]
    [InlineData("2025-12-31", 14)]
    [InlineData("2025-12-30", 0)]
    public void YiliniSonGunundeDolduran_Kazanir(string ayrilis, int gun) =>
        Hesap(Kisi("2025-01-01", ayrilis), "2026-12-28").AvailableOn(Tarih(ayrilis)).Should().Be(gun);

    /// <summary>Aynı işverendeki süreler birleşir (md. 54); biten dönemin hesabı değişmez.</summary>
    [Fact]
    public void YenidenIseAlinan_OncekiHizmetiSayilir_DonemleriAyriHesaptir()
    {
        var kisi = Kisi("2019-01-01", "2024-08-31");
        kisi.KeepFinishedEmployment(Guid.NewGuid(), default, "deneme");
        (kisi.HireDate, kisi.TerminationDate) = (Tarih("2026-01-01"), null);
        LeaveMovement[] hareketler = [Hareket(LeaveMovementKind.Usage, "2024-06-03", -10), Hareket(LeaveMovementKind.Usage, "2026-07-01", -4)];

        var donemler = EmploymentPeriod.Of(kisi);
        var ilk = LeaveAccount.Open(donemler[0], null, hareketler, Tarih("2026-12-28"));
        var ikinci = LeaveAccount.Open(donemler[1], null, hareketler, Tarih("2026-12-28"));

        ilk.Entries.Sum(e => e.Days).Should().Be((5 * 14) - 10);
        ikinci.Entries.Select(e => (e.Date, e.Days, e.ServiceYear)).Should().Equal(
            [(Tarih("2026-05-02"), 20, 6), (Tarih("2026-07-01"), -4, null)],
            "ilk dönemden 244 gün artmıştı: altıncı yıl 121 günde dolar ve yirmi gün kazandırır");
    }

    /// <summary>Tam yılla biten dönemin yılı, artık yıl farkı yüzünden sonraki dönemde ikinci kez sayılmamalı.</summary>
    [Theory]
    [InlineData("2025-01-01", "2025-12-31", "2028-06-01", "2029-06-01")]
    [InlineData("2024-01-01", "2024-12-31", "2026-06-01", "2027-06-01")]
    public void TamYillaBitenDonem_YeniDonemdeIlkYiliYenidenKazandirmaz(string giris, string cikis, string donus, string beklenen)
    {
        var kisi = Kisi(giris, cikis);
        kisi.KeepFinishedEmployment(Guid.NewGuid(), default, "deneme");
        (kisi.HireDate, kisi.TerminationDate) = (Tarih(donus), null);

        EmploymentPeriod.Of(kisi)[^1].CompletedYears(Tarih("2029-12-31")).First().Should().Be((Tarih(beklenen), 2));
    }

    [Fact]
    public void AcilisBakiyesi_OncekiHakEdislerinYerineGecer()
    {
        var hesap = Hesap(Kisi("2015-03-10"), "2026-12-28",
            Hareket(LeaveMovementKind.Opening, "2025-12-31", 7.5m), Hareket(LeaveMovementKind.Usage, "2026-02-02", -5));

        hesap.Entries.Select(e => (e.Date, e.Days, e.Balance)).Should().Equal(
            (Tarih("2025-12-31"), 7.5m, 7.5m), (Tarih("2026-02-02"), -5m, 2.5m), (Tarih("2026-03-10"), 20m, 22.5m));
        hesap.LacksOpening(Tarih("2026-12-28")).Should().BeFalse();
    }

    [Theory]
    [InlineData("2015-03-10", true)]
    [InlineData("2026-03-10", false)]
    public void AcilisiGirilmemisEskiPersonel_Isaretlenir(string giris, bool eksik) =>
        Hesap(Kisi(giris), "2026-12-28").LacksOpening(Tarih("2026-12-28")).Should().Be(eksik);

    /// <summary>Kanundan önce kazanılan izin yanlış kuralla hesaplanmaz; açılış bakiyesiyle girilir.</summary>
    [Fact]
    public void EskiKanunDonemi_Hesaplanmaz() =>
        Hesap(Kisi("2000-06-01"), "2004-06-01").Entries.Should().ContainSingle().Which.Date.Should().Be(Tarih("2004-06-01"));

    /// <summary>
    /// 1 Haziran'da kazanılacak izinden onaylanmış ağustos izni varken, mart izni o haktan karşılanamaz; kalan haktan
    /// verilen gün de ikinci kez verilemez.
    /// </summary>
    [Fact]
    public void KullanilabilirGun_IlerideOnaylanmisIzniVeKazanilmamisHakkiGozetir()
    {
        var kisi = Kisi("2024-06-01");
        var hesap = Hesap(kisi, "2026-03-02", Hareket(LeaveMovementKind.Usage, "2026-08-03", -20));

        hesap.AvailableOn(Tarih("2026-03-02")).Should().Be(8, "14 var; ağustosta 28 günden 20'si kullanılacak");
        hesap.AvailableOn(Tarih("2026-06-01")).Should().Be(8);
        Hesap(kisi, "2025-05-31").AvailableOn(Tarih("2025-05-31")).Should().Be(0);
        Hesap(kisi, "2025-06-01").AvailableOn(Tarih("2025-06-01")).Should().Be(14, "yıl dönümünde başlayan izin o günkü hakla karşılanır");
    }

    private static LeaveAccount Hesap(Employee kisi, string gun, params LeaveMovement[] hareketler) =>
        LeaveAccount.Open(EmploymentPeriod.Of(kisi)[^1], kisi.BirthDate, hareketler, Tarih(gun));

    private static Employee Kisi(string giris, string? ayrilis = null) => new()
    {
        CreationRequestId = Guid.NewGuid(),
        CreatedAtUtc = default,
        CreatedByUserId = "deneme",
        HireDate = Tarih(giris),
        TerminationDate = ayrilis is null ? null : Tarih(ayrilis),
    };

    private static LeaveMovement Hareket(LeaveMovementKind tur, string gun, decimal gunSayisi) => new()
    {
        EmployeeId = 1,
        Kind = tur,
        Date = Tarih(gun),
        Days = gunSayisi,
        CreatedAtUtc = default,
        CreatedByUserId = "deneme",
    };

    private static DateOnly Tarih(string gun) => DateOnly.Parse(gun, CultureInfo.InvariantCulture);
}
