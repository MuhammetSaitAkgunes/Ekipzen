using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Payroll.WorkPay;
using FluentAssertions;
using static Ekipzen.Tests.Unit.EkKazanc.HesapOrnegi;

namespace Ekipzen.Tests.Unit.EkKazanc;

/// <summary>Bir ayda hangi değerin, kimin sözüyle geçerli olduğu.</summary>
public sealed class GecerliOranTests
{
    [Fact]
    public void KuralYoksa_KanundakiDegerlerUygulanir_YemekYoktur()
    {
        PayRates.Statutory(Kasim).All.Should().BeEquivalentTo(
        [
            new AppliedRate(PayItem.Overtime, 1.5m, PayRateSource.Law),
            new AppliedRate(PayItem.ExtraHours, 1.25m, PayRateSource.Law),
            new AppliedRate(PayItem.RestDayWork, 1.5m, PayRateSource.Law),
            new AppliedRate(PayItem.HolidayWork, 1m, PayRateSource.Law),
            new AppliedRate(PayItem.MonthlyHours, 225m, PayRateSource.Law),
        ]);
        PayItemCatalog.Items.SelectMany(kalem => kalem.Law).Should().OnlyContain(satir => satir.Sources.Count > 0, "her sınır kaynağıyla durur");
    }

    /// <summary>Kabul ölçütü: kişide yalnız farklı kalem yazılır, ötekiler firmanınkini izler.</summary>
    [Fact]
    public void KisininKalemi_FirmaninOnuneGecer_OtekiKalemlerFirmadanVeKanundanGelir()
    {
        var oranlar = Oranlar(
            Kural(new(2026, 1, 1), null, (PayItem.Overtime, 2m), (PayItem.HolidayWork, 1.5m)),
            Kural(new(2026, 3, 1), Kisi, (PayItem.Overtime, 2.5m)),
            Kural(new(2026, 3, 1), Kisi + 1, (PayItem.HolidayWork, 3m)));

        oranlar.Find(PayItem.Overtime).Should().Be(new AppliedRate(PayItem.Overtime, 2.5m, PayRateSource.Employee));
        oranlar.Find(PayItem.HolidayWork).Should().Be(new AppliedRate(PayItem.HolidayWork, 1.5m, PayRateSource.Company));
        oranlar.Find(PayItem.ExtraHours).Should().Be(new AppliedRate(PayItem.ExtraHours, 1.25m, PayRateSource.Law));
        oranlar.Find(PayItem.DailyMeal).Should().BeNull();
    }

    /// <summary>Kabul ölçütü: kural değişince geçmiş ay aynı kalır.</summary>
    [Theory]
    [InlineData("2025-12-01", 1.5, PayRateSource.Law)]
    [InlineData("2026-01-01", 2, PayRateSource.Company)]
    [InlineData("2026-10-01", 2, PayRateSource.Company)]
    [InlineData("2026-11-01", 3, PayRateSource.Company)]
    [InlineData("2027-02-01", 1.5, PayRateSource.Law)]
    public void HerAy_KendiKuraliylaOkunur(string ay, decimal deger, PayRateSource kaynak)
    {
        PayRule[] kurallar =
        [
            Kural(new(2026, 11, 1), null, (PayItem.Overtime, 3m)),
            Kural(new(2026, 1, 1), null, (PayItem.Overtime, 2m)),
            Kural(new(2027, 1, 1), null),
        ];

        PayRates.Of(kurallar, Kisi, DateOnly.ParseExact(ay, "yyyy-MM-dd"), DateOnly.MinValue).Find(PayItem.Overtime)
            .Should().Be(new AppliedRate(PayItem.Overtime, deger, kaynak), "boş kural bir üstteki değere döndürür");
    }

    /// <summary>Kaydederken reddedilir; başka yoldan yazılmış ya da kanun sonradan yükselmişse de uygulanmaz.</summary>
    [Fact]
    public void KanununGerisindeKalanKayit_Uygulanmaz()
    {
        var oranlar = Oranlar(
            Kural(Kasim, null, (PayItem.Overtime, 2m)),
            Kural(Kasim, Kisi, (PayItem.Overtime, 1.49m), (PayItem.MonthlyHours, 240m), (PayItem.RestDayWork, 1.5m)));

        oranlar.Find(PayItem.Overtime).Should().Be(new AppliedRate(PayItem.Overtime, 2m, PayRateSource.Company));
        oranlar.Find(PayItem.MonthlyHours).Should().Be(new AppliedRate(PayItem.MonthlyHours, 225m, PayRateSource.Law));
        oranlar.Find(PayItem.RestDayWork)!.Source.Should().Be(PayRateSource.Employee, "tam sınırdaki değer geçerlidir");
    }

    /// <summary>Kanun ileride değişirse yeni satırın altında kalan değer de yazılamaz.</summary>
    [Fact]
    public void BilinenSonrakiKanun_KaydederkenDeAranir()
    {
        var kalem = PayItemCatalog.Of(PayItem.Overtime) with
        {
            Law = [new(new(2003, 7, 1), 1.5m, []), new(new(2028, 1, 1), 2m, [])],
        };

        kalem.BrokenLaw(1.75m, Kasim)!.Value.Should().Be(2m);
        kalem.BrokenLaw(2m, Kasim).Should().BeNull();
        kalem.BrokenLaw(1.4m, Kasim)!.Value.Should().Be(1.5m);
        kalem.FallsShort(1.75m, Kasim).Should().BeFalse("o ay eski kanun geçerlidir");
        kalem.FallsShort(1.75m, new(2028, 1, 1)).Should().BeTrue();
    }

    /// <summary>Yeniden işe alınan yeni sözleşmeyle çalışır; eski dönemin ayları yine eski kayıtla okunur.</summary>
    [Fact]
    public void YenidenIseAlinanda_EskiDoneminKaydiYeniyeTasinmaz()
    {
        EmploymentPeriod[] donemler = [new(new(2024, 1, 15), new(2025, 6, 30), 0, 0), new(new(2026, 11, 16), null, 1, 0)];

        PayTerms.ContractStart(donemler, Kasim).Should().Be(Kasim);
        PayTerms.ContractStart(donemler, new(2026, 10, 1)).Should().Be(DateOnly.MinValue);
        PayTerms.ContractStart([donemler[0]], Kasim).Should().Be(DateOnly.MinValue, "hiç ayrılmamış kişide eski tarihli kayıt geçerlidir");

        PayRule[] kurallar = [Kural(new(2024, 2, 1), Kisi, (PayItem.Overtime, 3m))];
        PayRates.Of(kurallar, Kisi, Kasim, PayTerms.ContractStart(donemler, Kasim)).Find(PayItem.Overtime)!.Source
            .Should().Be(PayRateSource.Law);
        PayRates.Of(kurallar, Kisi, new(2025, 5, 1), PayTerms.ContractStart(donemler, new(2025, 5, 1))).Find(PayItem.Overtime)!.Value
            .Should().Be(3m);
    }
}
