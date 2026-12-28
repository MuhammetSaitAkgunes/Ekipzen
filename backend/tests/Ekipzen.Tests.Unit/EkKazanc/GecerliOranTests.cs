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

        Oranlar(DateOnly.ParseExact(ay, "yyyy-MM-dd"), kurallar).Find(PayItem.Overtime)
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

        PayTerms.Current(donemler, Kasim).Should().Be(donemler[1]);
        PayTerms.Current(donemler, new(2026, 10, 1)).Should().Be(donemler[0]);

        var eskiKural = Kural(new(2024, 2, 1), Kisi, (PayItem.Overtime, 3m));
        Oranlar(Kasim, donemler, eskiKural).Find(PayItem.Overtime)!.Source.Should().Be(PayRateSource.Law);
        Oranlar(new(2025, 5, 1), donemler, eskiKural).Find(PayItem.Overtime)!.Value.Should().Be(3m);
    }

    /// <summary>10 Aralık'ta çıkıp 11'inde giren kişi: ayın iki dönemi ayrı ayrı okunur, biri ötekinin kaydını görmez.</summary>
    [Fact]
    public void AyniAydaIkiDonem_HerBiriKendiKaydiniOkur()
    {
        EmploymentPeriod eski = new(new(2025, 3, 17), new(2026, 12, 10), 0, 0), yeni = new(new(2026, 12, 11), null, 0, 0);
        EmploymentPeriod[] donemler = [eski, yeni];
        EmployeePayrollStatus ocak = Durum(new(2026, 1, 1)), aralik = Durum(new(2026, 12, 1)), donus = Durum(new(2026, 12, 11)),
            subat = Durum(new(2027, 2, 1));
        DateOnly ay = new(2026, 12, 1);

        PayTerms.TermsFrom(donemler, eski).Should().Be(DateOnly.MinValue);
        PayTerms.TermsFrom(donemler, yeni).Should().Be(new DateOnly(2026, 12, 11));
        new[] { ocak }.InForce(donemler, eski, ay).Should().BeSameAs(ocak);
        new[] { ocak }.InForce(donemler, yeni, ay).Should().BeNull("eski dönemin kaydı yeni döneme taşınmaz");
        new[] { ocak, aralik }.InForce(donemler, yeni, ay).Should().BeNull("ayın başı eski dönemindir");

        EmployeePayrollStatus[] hepsi = [subat, donus, ocak, aralik];
        hepsi.InForce(donemler, eski, ay).Should().BeSameAs(aralik);
        hepsi.InForce(donemler, yeni, ay).Should().BeSameAs(donus);
        hepsi.InForce(donemler, yeni, new(2027, 1, 1)).Should().BeSameAs(donus);
        hepsi.InForce(donemler, yeni, new(2027, 2, 1)).Should().BeSameAs(subat);
        hepsi.InForce(donemler, eski, new(2026, 11, 1)).Should().BeSameAs(ocak);

        PayRule[] kurallar = [Kural(new(2026, 1, 1), Kisi, (PayItem.Overtime, 3m)), Kural(new(2026, 12, 11), Kisi, (PayItem.Overtime, 2m))];
        PayRates.OfEmployee(kurallar, Kisi, donemler, eski, ay).Find(PayItem.Overtime)!.Value.Should().Be(3m);
        PayRates.OfEmployee(kurallar, Kisi, donemler, yeni, ay).Find(PayItem.Overtime)!.Value.Should().Be(2m);
        PayRates.OfEmployee([kurallar[0]], Kisi, donemler, yeni, ay).HasLapsedRule.Should().BeTrue();
    }

    [Fact]
    public void AraVeripDonende_GirisAyininBasiYeniDonemindir_TarihDuzeltmesiKaydiEskisineVermez()
    {
        EmploymentPeriod eski = new(new(2025, 3, 17), new(2026, 6, 30), 0, 0), yeni = new(new(2026, 11, 17), null, 0, 0);
        EmployeePayrollStatus agustos = Durum(new(2026, 8, 1)), kasim = Durum(new(2026, 11, 1));

        PayTerms.TermsFrom([eski, yeni], yeni).Should().Be(new DateOnly(2026, 11, 1));
        new[] { agustos, kasim }.InForce([eski, yeni], yeni, new(2026, 11, 1)).Should().BeSameAs(kasim);
        new[] { agustos }.InForce([eski, yeni], yeni, new(2026, 11, 1)).Should().BeNull("ayrıldıktan sonraki kayıt da eskisindendir");

        EmploymentPeriod ayrilan = eski with { End = new(2026, 12, 10) };
        var donus = Durum(new(2026, 12, 11));
        new[] { donus }.InForce([ayrilan, yeni with { Start = new(2026, 12, 14) }], yeni with { Start = new(2026, 12, 14) }, new(2026, 12, 1))
            .Should().BeSameAs(donus, "giriş günü birkaç gün ileri düzeltilince kayıt yeni dönemde kalır");
        new[] { donus }.InForce([ayrilan, yeni with { Start = new(2027, 1, 4) }], ayrilan, new(2026, 12, 1)).Should().BeNull();
    }

    private static EmployeePayrollStatus Durum(DateOnly gun) => new() { EffectiveFrom = gun, CreatedAtUtc = default, CreatedByUserId = "x" };
}
