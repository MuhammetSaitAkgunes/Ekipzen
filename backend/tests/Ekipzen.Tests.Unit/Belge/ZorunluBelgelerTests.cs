using Ekipzen.Domain.Documents;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Belge;

/// <summary>Neyin eksik, neyin süresi dolmuş sayıldığı.</summary>
public sealed class ZorunluBelgelerTests
{
    private static readonly DateOnly Bugun = new(2026, 12, 25);
    private static readonly string[] HerPersonelde =
        ["identity_card", "employment_contract", "sgk_entry", "privacy_notice", "health_report", "safety_training"];

    [Fact]
    public void BosDosyada_ZorunlularEksiktir_AyrilandaCikisBildirgesiDe()
    {
        Eksikler().Missing.Should().Equal(HerPersonelde);
        RequiredDocuments.Check(hasLeft: true, [], Bugun).Missing.Should().Equal([.. HerPersonelde, "sgk_exit"]);
    }

    [Fact]
    public void YuklenenTur_EksiktenDuser_IstegeBagliTurSayilmaz()
    {
        var eksikler = Eksikler(new DocumentOnFile(1, "sgk_entry", null), new DocumentOnFile(2, "photo", Bugun.AddDays(-1)));

        eksikler.Missing.Should().Equal(HerPersonelde.Except(["sgk_entry"]));
        eksikler.Expired.Should().BeEmpty();
    }

    /// <summary>Belgeler yükleme sırasıyla; sayı son tarihin bugüne uzaklığı, boş olan tarihsizdir.</summary>
    [Theory]
    [InlineData(null, new[] { "" })]
    [InlineData(null, new[] { "0" })]
    [InlineData(-1, new[] { "-1" })]
    [InlineData(null, new[] { "-1", "30" })]
    [InlineData(null, new[] { "30", "-1" })]
    [InlineData(-1, new[] { "-1", "-40" })]
    [InlineData(null, new[] { "-1", "" })]
    [InlineData(-1, new[] { "", "-1" })]
    [InlineData(-1, new[] { "-40", "", "-1" })]
    public void SuresiDolan_EnYenisineBakilarakBulunur(int? beklenen, string[] sonTarihler)
    {
        var raporlar = sonTarihler.Select((gun, sira) => new DocumentOnFile(
            sira + 1, "health_report", gun.Length == 0 ? null : Bugun.AddDays(int.Parse(gun, null))));

        var eksikler = Eksikler([.. raporlar]);

        eksikler.Missing.Should().NotContain("health_report");
        eksikler.Expired.Should().Equal(
            beklenen is { } dolan ? [new ExpiredDocument("health_report", Bugun.AddDays(dolan))] : []);
    }

    [Fact]
    public void AyrilaninSuresiDolanBelgesi_UyariVermez_EksikDeSayilmaz()
    {
        var sonuc = RequiredDocuments.Check(
            hasLeft: true, [new DocumentOnFile(1, "health_report", Bugun.AddYears(-1))], Bugun);

        sonuc.Expired.Should().BeEmpty();
        sonuc.Missing.Should().NotContain("health_report");
    }

    private static DocumentGaps Eksikler(params DocumentOnFile[] belgeler) =>
        RequiredDocuments.Check(hasLeft: false, belgeler, Bugun);
}
