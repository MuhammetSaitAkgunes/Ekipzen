using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using FluentAssertions;
using static Ekipzen.Tests.Unit.EkKazanc.HesapOrnegi;

namespace Ekipzen.Tests.Unit.EkKazanc;

public sealed class HesapFormuTests
{
    /// <summary>
    /// Kabul ölçütü: kanunun altındaki değer reddedilir ve dayanağı söylenir; tam sınır ve üstü geçer. Sınırı madde değil
    /// karar koyduysa ikisi de yazılır, yoksa maddeye bakan bulamazdı.
    /// </summary>
    [Theory]
    [InlineData(PayItem.Overtime, 1.49, 1.5, "Fazla çalışma en az 1,5 olabilir. Dayanak: 4857 sayılı İş Kanunu md. 41; İş Kanununa İlişkin Fazla Çalışma ve Fazla Sürelerle Çalışma Yönetmeliği md. 4.")]
    [InlineData(PayItem.ExtraHours, 1.24, 1.25, "Fazla süreli çalışma en az 1,25 olabilir. Dayanak: 4857 sayılı İş Kanunu md. 41; İş Kanununa İlişkin Fazla Çalışma ve Fazla Sürelerle Çalışma Yönetmeliği md. 4.")]
    [InlineData(PayItem.RestDayWork, 1, 1.5, "Hafta tatilinde çalışma en az 1,5 olabilir. Dayanak: 4857 sayılı İş Kanunu md. 46; Yargıtay 9. HD, 14.10.2019, E. 2016/7708 K. 2019/18054 (çalışılan hafta tatili bir buçuk yevmiye).")]
    [InlineData(PayItem.HolidayWork, 0, 1, "Resmî tatilde çalışma en az 1 olabilir. Dayanak: 4857 sayılı İş Kanunu md. 47.")]
    [InlineData(PayItem.MonthlyHours, 225.01, 225, "Aylık çalışma saati en çok 225 olabilir. Dayanak: 4857 sayılı İş Kanunu md. 63; Yargıtay 9. HD, 27.11.2025, E. 2025/7762 K. 2025/9251 (haftası 45 saat olanda aylık ücret 225'e bölünür).")]
    public void KanununGerisi_DayanagiylaReddedilir(PayItem kalem, decimal gerisi, decimal sinir, string ileti)
    {
        Hatalar(Kural(kalem, gerisi)).Should().Equal((kalem.ToString(), ileti));
        Hatalar(Kural(kalem, sinir)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(PayItem.Overtime, 15)]
    [InlineData(PayItem.Overtime, 1.555)]
    [InlineData(PayItem.DailyMeal, -1)]
    [InlineData(PayItem.DailyMeal, 100_000.01)]
    [InlineData(PayItem.MonthlyHours, 22)]
    [InlineData(PayItem.MonthlyHours, 29.99)]
    public void AnlamsizDeger_KalemininAdiylaReddedilir(PayItem kalem, decimal deger) =>
        Hatalar(Kural(kalem, deger)).Should().ContainSingle().Which.Alan.Should().Be(kalem.ToString());

    [Fact]
    public void KuralFormu_BosKalemeIzinVerir_YinelenenKalemiReddeder()
    {
        Hatalar(new(null, Kasim, null, [])).Should().BeEmpty("bir üstteki değerlere dönmenin yolu budur");
        Hatalar(new(null, Kasim, null, null!)).Should().ContainSingle();
        Hatalar(new(null, Kasim, null, [new(PayItem.Overtime, 2m), new(PayItem.Overtime, 3m)])).Should().ContainSingle();
        Hatalar(new(null, Kasim, null, [new((PayItem)99, 2m)])).Should().ContainSingle();
        Hatalar(new(null, Kasim, null, [new(PayItem.Overtime, 1m), new(PayItem.HolidayWork, 0.5m)])).Select(h => h.Alan)
            .Should().Equal("Overtime", "HolidayWork");
    }

    [Theory]
    [InlineData(2026, 11, 2, false)]
    [InlineData(2003, 6, 1, false)]
    [InlineData(2003, 7, 1, true)]
    [InlineData(2028, 12, 1, true)]
    [InlineData(2029, 1, 1, false)]
    public void GecerlilikAyi_AyinIlkGunuVeMakulAraliktadir(int yil, int ay, int gun, bool gecer)
    {
        var tarih = new DateOnly(yil, ay, gun);

        Hatalar(new(null, tarih, null, [])).Should().HaveCount(gecer ? 0 : 1);
        UcretHatalari(new(Kisi, tarih, null, 45_000m, WageBasis.Net)).Should().HaveCount(
            gecer || gun != 1 ? 0 : 1, "işe dönenin ücreti ay ortasında başlayabilir; hangi gün olduğuna dönemlerine bakılarak karar verilir");
    }

    [Fact]
    public void Ucret_SinirlariVeKurusuDenetlenir()
    {
        foreach (var gecerli in new[] { 0.01m, 45_000.50m, 9_999_999.99m })
        {
            UcretHatalari(new(Kisi, Kasim, null, gecerli, WageBasis.Gross)).Should().BeEmpty();
        }

        foreach (var gecersiz in new decimal?[] { null, 0m, -1m, 45_000.505m, 10_000_000m })
        {
            UcretHatalari(new(Kisi, Kasim, null, gecersiz, WageBasis.Gross)).Should().ContainSingle()
                .Which.Should().NotContain("45", "ileti girilen değeri yinelemez");
        }
    }

    [Fact]
    public void Ucret_NetMiBrutMuSecilmeden_Kaydedilmez()
    {
        UcretHatalari(new(Kisi, Kasim, null, 45_000m, null)).Should().ContainSingle();
        UcretHatalari(new(Kisi, Kasim, null, 45_000m, (WageBasis)7)).Should().ContainSingle();
    }

    private static SavePayRuleCommand Kural(PayItem kalem, decimal deger) => new(null, Kasim, null, [new(kalem, deger)]);

    private static List<(string Alan, string Ileti)> Hatalar(SavePayRuleCommand komut) =>
        [.. new SavePayRuleCommandValidator(new SabitSaat()).Validate(komut).Errors.Select(h => (h.PropertyName, h.ErrorMessage))];

    private static List<string> UcretHatalari(SaveWageCommand komut) =>
        [.. new SaveWageCommandValidator(new SabitSaat()).Validate(komut).Errors.Select(h => h.ErrorMessage)];

    private sealed class SabitSaat : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 28, 9, 0, 0, TimeSpan.Zero);
    }
}
