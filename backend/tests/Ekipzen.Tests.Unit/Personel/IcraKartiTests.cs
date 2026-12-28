using Ekipzen.Application;
using Ekipzen.Application.Features.Garnishments;
using Ekipzen.Domain.Garnishments;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Unit.Personel;

/// <summary>İcra kaydının kuralları. Dosyalar uydurmadır.</summary>
public sealed class IcraKartiTests
{
    private static readonly DateOnly Bugun = new(2026, 12, 25);

    private static readonly GarnishmentCard Gecerli = new()
    {
        Office = "Deneme 3. İcra Dairesi",
        FileNumber = "2026/90001",
        ServedOn = new DateOnly(2026, 10, 5),
        DeductionType = DeductionType.Enforcement,
        DebtAmount = 1_000m,
        Rate = "1/4",
        Status = GarnishmentStatus.Open,
    };

    private static readonly GarnishmentCard SurenNafaka =
        Gecerli with { DeductionType = DeductionType.Alimony, DebtAmount = null, Rate = null, MonthlyAmount = 3_000m };

    private readonly IValidator<GarnishmentCard> _kurallar;

    public IcraKartiTests()
    {
        var servisler = new ServiceCollection().AddApplication();
        servisler.AddSingleton<TimeProvider>(new SabitSaat());
        _kurallar = servisler.BuildServiceProvider().GetRequiredService<IValidator<GarnishmentCard>>();
    }

    [Theory]
    [InlineData("1/4", "1/4")]
    [InlineData(" 2 / 8 ", "1/4")]
    [InlineData("%25", "1/4")]
    [InlineData("% 12,5", "1/8")]
    [InlineData("%12.05", "241/2000")]
    [InlineData("%100", "1/1")]
    [InlineData("1/3", "1/3")]
    [InlineData("%33,33", "3333/10000")]
    [InlineData("%8,33", "833/10000")]
    [InlineData("%0,01", "1/10000")]
    [InlineData("25", null)]
    [InlineData("0/4", null)]
    [InlineData("1/0", null)]
    [InlineData("5/4", null)]
    [InlineData("%101", null)]
    [InlineData("%0", null)]
    [InlineData("%33,333", null)]
    [InlineData("dörtte bir", null)]
    public void Oran_IkiYazilistanTekKesreCevrilir(string yazilan, string? beklenen)
    {
        DeductionRate.Parse(yazilan)?.ToString().Should().Be(beklenen);
        var kart = Gecerli with { Rate = yazilan };
        if (beklenen is null)
        {
            Hatalar(kart).Should().Equal(nameof(GarnishmentCard.Rate));
        }
        else
        {
            kart.Should().Be(Gecerli with { Rate = beklenen });
            Hatalar(kart).Should().BeEmpty();
        }
    }

    [Fact]
    public void BorcTutari_YalnizNafakadaBosKalabilir()
    {
        Hatalar(Gecerli with { DebtAmount = null }).Should().Equal(nameof(GarnishmentCard.DebtAmount));
        Hatalar(Gecerli with { DebtAmount = null, DeductionType = DeductionType.PublicDebt })
            .Should().Equal(nameof(GarnishmentCard.DebtAmount));
        Hatalar(SurenNafaka).Should().BeEmpty();
    }

    /// <summary>
    /// Kabul ölçütü: bordronun hesaplayamadığı nafaka kayıtta reddedilir. Oran birikmiş borca, aylık tutar süren nafakaya
    /// aittir; oranı olup borcu olmayan ya da borcu olup oranı olmayan kayıt eksiktir.
    /// </summary>
    [Fact]
    public void Nafaka_YalnizOranlaYaDaYalnizBorclaGirilemez()
    {
        Hatalar(SurenNafaka with { Rate = "1/4", MonthlyAmount = null }).Should().Equal(nameof(GarnishmentCard.DebtAmount));
        Hatalar(SurenNafaka with { Rate = "1/4" }).Should().Equal(nameof(GarnishmentCard.DebtAmount));
        Hatalar(SurenNafaka with { DebtAmount = 9_000m, MonthlyAmount = null }).Should().Equal(nameof(GarnishmentCard.Rate));
        Hatalar(SurenNafaka with { DebtAmount = 9_000m }).Should().Equal(nameof(GarnishmentCard.Rate));

        Hatalar(SurenNafaka with { DebtAmount = 9_000m, Rate = "1/4", MonthlyAmount = null }).Should().BeEmpty();
        Hatalar(SurenNafaka with { DebtAmount = 9_000m, Rate = "1/4" }).Should().BeEmpty();
        Hatalar(Gecerli with { Rate = null, MonthlyAmount = 500m }).Should().BeEmpty("kural yalnız nafakanındır");
    }

    [Fact]
    public void EksikYazilmisEskiNafaka_KapatilabilirVeDurdurulabilir()
    {
        var eski = SurenNafaka with { Rate = "1/4" };

        Hatalar(eski with { Status = GarnishmentStatus.Suspended }).Should().BeEmpty();
        Hatalar(eski with { Status = GarnishmentStatus.Closed, ClosedOn = Bugun }).Should().BeEmpty();
    }

    [Fact]
    public void OkunamayanKarakter_AlaninAdiylaReddedilir() =>
        Hatalar(Gecerli with { Office = "D\uFFFE", FileNumber = "1\u0000", Creditor = "\uFFFD" }).Should().Equal(
            nameof(GarnishmentCard.Office), nameof(GarnishmentCard.FileNumber), nameof(GarnishmentCard.Creditor));

    [Fact]
    public void Kesinti_OranSabitTutarYaDaIkisi()
    {
        Hatalar(Gecerli with { Rate = null, MonthlyAmount = 500 }).Should().BeEmpty();
        Hatalar(Gecerli with { MonthlyAmount = 500 }).Should().BeEmpty();
        Hatalar(Gecerli with { Rate = null }).Should().Equal(nameof(GarnishmentCard.Rate));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.001)]
    [InlineData(10.005)]
    [InlineData(1_000_000_000)]
    public void GecersizTutar_Reddedilir(double tutar) =>
        Hatalar(Gecerli with { DebtAmount = (decimal)tutar, MonthlyAmount = (decimal)tutar })
            .Should().Equal(nameof(GarnishmentCard.DebtAmount), nameof(GarnishmentCard.MonthlyAmount));

    [Fact]
    public void KapanisTarihi_DurumlaBirlikteYazilir()
    {
        var kapali = Gecerli with { Status = GarnishmentStatus.Closed, ClosedOn = Bugun };

        Hatalar(kapali).Should().BeEmpty();
        Hatalar(kapali with { ClosedOn = null }).Should().Equal(nameof(GarnishmentCard.ClosedOn));
        Hatalar(kapali with { Status = GarnishmentStatus.Suspended }).Should().Equal(nameof(GarnishmentCard.ClosedOn));
        Hatalar(kapali with { ClosedOn = Gecerli.ServedOn!.Value.AddDays(-1) }).Should().Equal(nameof(GarnishmentCard.ClosedOn));
        Hatalar(kapali with { ClosedOn = Bugun.AddDays(1) }).Should().Equal(nameof(GarnishmentCard.ClosedOn));
        Hatalar(Gecerli with { ServedOn = Bugun.AddDays(1) }).Should().Equal(nameof(GarnishmentCard.ServedOn));
    }

    [Fact]
    public void KaydinMetni_BorcBilgisiTasimaz()
    {
        new CreateGarnishmentCommand(1, Guid.Empty, Gecerli).ToString().Should().NotContain("90001").And.NotContain("Deneme");
        new UpdateGarnishmentCommand(1, 1, [], Gecerli).ToString().Should().NotContain("90001");
        new GarnishmentDto(1, [], Gecerli).ToString().Should().NotContain("90001");
    }

    private IEnumerable<string> Hatalar(GarnishmentCard kart) =>
        _kurallar.Validate(kart).Errors.Select(h => h.PropertyName).Distinct();

    /// <summary>UTC'de 24 Aralık akşamı, Türkiye'de 25 Aralık.</summary>
    private sealed class SabitSaat : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 24, 22, 0, 0, TimeSpan.Zero);
    }
}
