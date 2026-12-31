using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Application.Features.Personnel.Import;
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

    [Fact]
    public void AdBaskaYerdenBolunmusse_FarkSayilmaz() =>
        CardCompletion.Of(Yalin, Yalin with { FirstName = "Ayşe", LastName = "Nur Yılmaz" }).Differences.Should().BeEmpty();

    [Fact]
    public void SigortaDurumu_AyniKuralla_Tamamlanir()
    {
        var kayitli = new PayrollStatusValues(InsuranceStatus.SupportPremium, null, null, false);

        var sonuc = CardCompletion.Of(kayitli, new PayrollStatusValues(InsuranceStatus.FullCoverage, "05510", null, true));

        sonuc.Result.Should().Be(kayitli with { Incentive = "05510" });
        sonuc.Filled.Should().Equal(ImportField.Incentive);
        sonuc.Differences.Should().BeEquivalentTo([ImportField.Insurance, ImportField.AppliesMinimumWageExemption]);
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
