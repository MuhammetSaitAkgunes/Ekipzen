using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Import;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Personel.Aktarim;

/// <summary>Kabul ölçütü: yeniden aktarma yalnız boş alanı doldurur, dolu alan hiçbir zaman değişmez.</summary>
public sealed class KartTamamlamaTests
{
    private const string Iban = "TR330006100519786457841326";

    private static readonly EmployeeCard Yalin = new() { FirstName = "Ayşe Nur", LastName = "Yılmaz", HireDate = new(2026, 1, 5) };

    [Fact]
    public void BosAlanDolar_DoluAlanKalir_FarkiSoylenir()
    {
        var kayitli = Yalin with { JobTitle = "Uzman", Department = "MUHASEBE" };

        var sonuc = CardCompletion.Of(kayitli, Yalin with { JobTitle = "Şef", Department = "Muhasebe", OccupationCode = "2411.05", Iban = Iban });

        sonuc.Result.Should().Be(kayitli with { OccupationCode = "2411.05", Iban = Iban });
        sonuc.Filled.Should().BeEquivalentTo([ImportField.OccupationCode, ImportField.Iban]);
        sonuc.Differences.Should().Equal([ImportField.JobTitle], "büyük küçük harf farkı fark değildir");
        kayitli.Iban.Should().BeNull("kayıtlı kartın kendisi değişmez");
    }

    [Fact]
    public void DosyadaBosOlan_KayitliyiSilmez()
    {
        var kayitli = Yalin with { Iban = Iban, Phone = "05550000000" };

        var sonuc = CardCompletion.Of(kayitli, Yalin);

        (sonuc.Result, sonuc.Filled.Count, sonuc.Differences.Count).Should().Be((kayitli, 0, 0));
    }

    /// <summary>Bir bankanın adıyla başka bir bankanın hesabı yan yana gelmemeli.</summary>
    [Fact]
    public void BirlikteAnlamliAlanlardanBiriFarkliysa_OtekilerDeAlinmaz()
    {
        var kayitli = Yalin with { BankName = "Örnek Banka" };

        var sonuc = CardCompletion.Of(kayitli, Yalin with { BankName = "Başka Banka", BankAccountNumber = "123", Department = "Depo" });

        sonuc.Result.Should().Be(kayitli with { Department = "Depo" });
        sonuc.Differences.Should().BeEquivalentTo([ImportField.BankName, ImportField.BankAccountNumber]);

        var ayrilan = Yalin with { TerminationDate = new(2026, 6, 30) };
        CardCompletion.Of(ayrilan, Yalin with { TerminationDate = new(2026, 7, 31), TerminationReason = "03" }).Result.Should().Be(ayrilan);
        CardCompletion.Of(ayrilan, ayrilan with { TerminationReason = "03" }).Filled.Should().Equal(ImportField.TerminationReason);
    }

    /// <summary>Kartta hesap, dosyada başka bir bankanın hesabı: aynı hesabı anlattıklarını hiçbir şey söylemez.</summary>
    [Fact]
    public void KarttakiHesabiDosyaDogrulamiyorsa_BankaBilgisiAlinmaz()
    {
        Alinmaz(Yalin with { Iban = Iban }, Yalin with { BankName = "Başka Banka", BankBranch = "77", BankAccountNumber = "555" });
        Alinmaz(Yalin with { BankAccountNumber = "999" }, Yalin with { BankName = "Başka Banka", Iban = Iban });
        Alinmaz(Yalin with { Iban = Iban, BankName = "Örnek Banka" }, Yalin with { BankName = "Örnek Banka", BankAccountNumber = "555" });
        Alinmaz(Yalin with { BankName = "Örnek Banka" }, Yalin with { Iban = Iban });

        CardCompletion.Of(Yalin with { Iban = Iban }, Yalin with { Iban = Iban, BankName = "Örnek Banka" }).Filled.Should().Equal(ImportField.BankName);
        CardCompletion.Of(Yalin with { BankName = "Örnek Banka" }, Yalin with { BankName = "ÖRNEK BANKA", Iban = Iban }).Filled.Should().Equal(ImportField.Iban);

        static void Alinmaz(EmployeeCard kayitli, EmployeeCard dosya)
        {
            var sonuc = CardCompletion.Of(kayitli, dosya with { Department = "Depo" });
            sonuc.Result.Should().Be(kayitli with { Department = "Depo" });
            sonuc.Differences.Should().NotBeEmpty();
        }
    }

    [Fact]
    public void AdBaskaYerdenBolunmusse_FarkSayilmaz() =>
        CardCompletion.Of(Yalin, Yalin with { FirstName = "Ayşe", LastName = "Nur Yılmaz" }).Differences.Should().BeEmpty();

    [Fact]
    public void SigortaDurumu_AyniKuralla_Tamamlanir()
    {
        var kayitli = new PayrollStatusValues(InsuranceStatus.FullCoverage, null, null, false);

        var sonuc = CardCompletion.Of(kayitli, new PayrollStatusValues(InsuranceStatus.FullCoverage, "05510", null, true));

        sonuc.Result.Should().Be(kayitli with { Incentive = "05510" });
        sonuc.Filled.Should().Equal(ImportField.Incentive);
        sonuc.Differences.Should().Equal(ImportField.AppliesMinimumWageExemption);
    }

    /// <summary>Herkes için seçilen teşvik, kartında emekli yazana uymaz; sigorta durumu seçilmemiş olsa da.</summary>
    [Theory]
    [InlineData(InsuranceStatus.FullCoverage)]
    [InlineData(null)]
    public void SigortaDurumuBaskaOlana_TesvikVeVergiBilgisiYazilmaz(InsuranceStatus? secilen)
    {
        var emekli = new PayrollStatusValues(InsuranceStatus.SupportPremium, null, null, null);

        var sonuc = CardCompletion.Of(emekli, new PayrollStatusValues(secilen, "05510", DisabilityDegree.None, true));

        (sonuc.Result, sonuc.Filled.Count).Should().Be((emekli, 0));
        sonuc.Differences.Should().Contain([ImportField.Incentive, ImportField.Disability, ImportField.AppliesMinimumWageExemption]);
        CardCompletion.Of(emekli, new PayrollStatusValues(InsuranceStatus.SupportPremium, null, DisabilityDegree.None, null)).Filled.Should().Equal(ImportField.Disability);
    }

    /// <summary>Kartın her alanı tamamlanabilmeli; sonradan eklenen bir alan sessizce atlanmamalı.</summary>
    [Fact]
    public void KartinHerAlani_Tamamlanir()
    {
        var dolu = DoluKart();

        var sonuc = CardCompletion.Of(new EmployeeCard { FirstName = dolu.FirstName, LastName = dolu.LastName }, dolu);

        sonuc.Result.Should().Be(dolu);
        CardCompletion.Written(dolu).Select(alan => alan.ToString())
            .Should().BeEquivalentTo(typeof(EmployeeCard).GetProperties().Select(alan => alan.Name));
    }

    private static EmployeeCard DoluKart()
    {
        var kart = new EmployeeCard();
        foreach (var alan in typeof(EmployeeCard).GetProperties())
        {
            var tip = Nullable.GetUnderlyingType(alan.PropertyType) ?? alan.PropertyType;
            alan.SetValue(kart, tip == typeof(string) ? alan.Name : tip == typeof(DateOnly) ? new DateOnly(2026, 1, 5) : Enum.GetValues(tip).GetValue(0));
        }

        return kart;
    }
}
