using Ekipzen.Domain.Garnishments;
using Ekipzen.Domain.Payroll;
using FluentAssertions;
using static Ekipzen.Tests.Unit.Bordro.BordroOrnegi;

namespace Ekipzen.Tests.Unit.Bordro;

/// <summary>Net ücret hep 40.000 lira; oranlar yazıdan gelmiş sayılır.</summary>
public sealed class IcraKesintisiTests
{
    private static readonly GarnishmentClaim Dosya = new()
    {
        GarnishmentId = 1,
        Type = DeductionType.Enforcement,
        Status = GarnishmentStatus.Open,
        ServedOn = new DateOnly(2026, 6, 1),
        SortOrder = 1,
        RateNumerator = 1,
        RateDenominator = 4,
        DebtAmount = 100_000m,
        PaidTowardDebt = 0m,
    };

    private static readonly GarnishmentClaim Nafaka = Dosya with
    {
        Type = DeductionType.Alimony,
        RateNumerator = null,
        RateDenominator = null,
        MonthlyAmount = 6_000m,
        DebtAmount = null,
    };

    [Fact]
    public void Oran_NettenKesilir_NetVeMaliyetDegismez()
    {
        var bordro = Kesinti(Dosya);

        bordro.Garnishments.Should().Equal(Kesilen(1, 10_000m));
        (bordro.NetPay, bordro.AmountPayable).Should().Be((40_000m, 30_000m));
    }

    [Fact]
    public void UctteBir_YuzdeyeCevrilmeden_KurusaYuvarlanir() =>
        Kesinti(Dosya with { RateDenominator = 3 }).GarnishmentTotal.Should().Be(13_333.33m);

    [Fact]
    public void AylikTutar_BorcaSayilir() =>
        Kesinti(Dosya with { RateNumerator = null, RateDenominator = null, MonthlyAmount = 2_500m })
            .Garnishments.Should().Equal(Kesilen(1, 2_500m));

    [Fact]
    public void Ondeki_Bitmeden_SonrakineGecilmez_GirisSirasiOnemsiz() =>
        Kesinti(Dosya with { GarnishmentId = 2, SortOrder = 7 }, Dosya)
            .Garnishments.Should().Equal(Kesilen(1, 10_000m), Satir(2, GarnishmentLineState.Waiting));

    /// <summary>Öndeki 3.000 lirayla biter; sonraki kendi dörtte birinin kalanını alır, toplam 10.000'i aşmaz.</summary>
    [Fact]
    public void Ondeki_BuAyBiterse_KalanPaySonrakineGecer()
    {
        var bordro = Kesinti(
            Dosya with { PaidTowardDebt = 97_000m },
            Dosya with { GarnishmentId = 2, SortOrder = 2 },
            Dosya with { GarnishmentId = 3, SortOrder = 3 });

        bordro.Garnishments.Should().Equal(
            Kesilen(1, 3_000m), Kesilen(2, 7_000m), Satir(3, GarnishmentLineState.Waiting));
    }

    [Fact]
    public void BorcuBiten_Kesilmez_SirayiTutmaz() =>
        Kesinti(Dosya with { PaidTowardDebt = 100_000m }, Dosya with { GarnishmentId = 2, SortOrder = 2 })
            .Garnishments.Should().Equal(Satir(1, GarnishmentLineState.PaidOff), Kesilen(2, 10_000m));

    [Fact]
    public void Durdurulan_Kesilmez_SirayiTutmaz() =>
        Kesinti(Dosya with { Status = GarnishmentStatus.Suspended }, Dosya with { GarnishmentId = 2, SortOrder = 2 })
            .Garnishments.Should().Equal(Satir(1, GarnishmentLineState.Suspended), Kesilen(2, 10_000m));

    [Fact]
    public void KapananVeAydanSonraTebligEdilen_BordrodaGorunmez() =>
        Kesinti(
            Dosya with { Status = GarnishmentStatus.Closed, SortOrder = null },
            Dosya with { ServedOn = new DateOnly(2026, 12, 1) })
            .Garnishments.Should().BeEmpty();

    /// <summary>Nafaka sırada sonda olsa da önce ve bütün kesilir; dörtte bir, kalan 34.000 liradan bulunur.</summary>
    [Fact]
    public void SurenNafaka_SiraBeklemez_OranKalandanBulunur() =>
        Kesinti(Dosya, Nafaka with { GarnishmentId = 2, SortOrder = 2 })
            .Garnishments.Should().Equal(
                Kesilen(1, 8_500m),
                new GarnishmentLine(2, GarnishmentLineState.Deducted, 6_000m, 0m));

    /// <summary>Aynı dosyada süren ve birikmiş nafaka: birikmiş kısım öteki dosyalarla sıraya girer.</summary>
    [Fact]
    public void BirikmisNafaka_SirayaGirer_SurenNafakaBorctanDusmez()
    {
        var ikisi = Nafaka with { RateNumerator = 1, RateDenominator = 4, DebtAmount = 20_000m };

        Kesinti(ikisi, Dosya with { GarnishmentId = 2, SortOrder = 2 })
            .Garnishments.Should().Equal(
                new GarnishmentLine(1, GarnishmentLineState.Deducted, 6_000m, 8_500m),
                Satir(2, GarnishmentLineState.Waiting));
        Kesinti(ikisi with { SortOrder = 2 }, Dosya with { GarnishmentId = 2, SortOrder = 1 })
            .Garnishments.Should().Equal(
                Kesilen(2, 8_500m),
                new GarnishmentLine(1, GarnishmentLineState.Deducted, 6_000m, 0m));
    }

    [Fact]
    public void Nafaka_NetiAsamaz()
    {
        var bordro = Kesinti(Nafaka with { MonthlyAmount = 45_000m }, Dosya with { GarnishmentId = 2, SortOrder = 2 });

        (bordro.GarnishmentTotal, bordro.AmountPayable).Should().Be((40_000m, 0m));
    }

    [Fact]
    public void NafakaDisinda_HemOranHemTutar_Reddedilir() =>
        Hesap.Calculate(Net40Bin(Dosya with { MonthlyAmount = 1_000m }))
            .Refusals.Should().ContainSingle().Which.Reason.Should().Be(RefusalReason.NotSupported);

    /// <summary>
    /// Süren nafaka aylık tutarla, birikmiş nafaka borç ve oranla yazılır. Yalnız biri yazılmışsa oranın ya da borcun
    /// hangisi için olduğu bilinmez: süren nafaka icranın arkasında bekletilebilir, birikmiş borç hiç kesilmeyebilir.
    /// </summary>
    [Theory]
    [InlineData(null, true, null)]
    [InlineData(6_000, true, null)]
    [InlineData(6_000, false, 20_000)]
    [InlineData(null, false, 20_000)]
    public void Nafakada_OranIleBorcBirlikteYazilmamissa_Reddedilir(int? aylik, bool oranVar, int? borc)
    {
        var nafaka = Nafaka with
        {
            GarnishmentId = 2,
            SortOrder = 2,
            MonthlyAmount = aylik,
            RateNumerator = oranVar ? 1 : null,
            RateDenominator = oranVar ? 2 : null,
            DebtAmount = borc,
        };

        Hesap.Calculate(Net40Bin(Dosya, nafaka))
            .Refusals.Should().ContainSingle().Which.Reason.Should().Be(RefusalReason.NotSupported);
        Kesinti(Dosya, nafaka with { Status = GarnishmentStatus.Closed })
            .Garnishments.Should().Equal([Kesilen(1, 10_000m)], "kapanan dosya bordroyu durdurmaz");
        Kesinti(Dosya, nafaka with { Status = GarnishmentStatus.Suspended })
            .Garnishments.Should().Equal(Kesilen(1, 10_000m), Satir(2, GarnishmentLineState.Suspended));
    }

    [Fact]
    public void YalnizBirikmisNafaka_SirayaGirer() =>
        Kesinti(Nafaka with { MonthlyAmount = null, RateNumerator = 1, RateDenominator = 4, DebtAmount = 20_000m })
            .Garnishments.Should().Equal(Kesilen(1, 10_000m));

    [Fact]
    public void IcraKaydinin_AlanlariOkunur()
    {
        var kayit = new Garnishment
        {
            EmployeeId = 5,
            CreationRequestId = Guid.NewGuid(),
            CreatedAtUtc = default,
            CreatedByUserId = "deneme",
            ServedOn = Dosya.ServedOn,
            DeductionType = Dosya.Type,
            Status = Dosya.Status,
            SortOrder = 4,
            RateNumerator = 1,
            RateDenominator = 4,
            MonthlyAmount = 750m,
            DebtAmount = 100_000m,
        };

        GarnishmentClaim.From(kayit, 1_500m).Should().Be(
            Dosya with { GarnishmentId = 0, SortOrder = 4, MonthlyAmount = 750m, PaidTowardDebt = 1_500m });
    }

    [Fact]
    public void KaydinMetni_BorcYazmaz()
    {
        Dosya.ToString().Should().Be(nameof(GarnishmentClaim));
        Kesilen(1, 10_000m).ToString().Should().Be(nameof(GarnishmentLine));
    }

    private static PayrollStatement Kesinti(params GarnishmentClaim[] dosyalar) => Hesapla(Net40Bin(dosyalar));

    private static PayrollInput Net40Bin(params GarnishmentClaim[] dosyalar) =>
        Girdi(40_000m) with { Basis = WageBasis.Net, Garnishments = dosyalar };

    private static GarnishmentLine Kesilen(int no, decimal tutar) => new(no, GarnishmentLineState.Deducted, 0m, tutar);

    private static GarnishmentLine Satir(int no, GarnishmentLineState durum) => new(no, durum, 0m, 0m);
}
