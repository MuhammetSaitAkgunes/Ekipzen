using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Common;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Personel;

/// <summary>SGK'nın kod listeleri ve bunları taşıyan kayıtların metni.</summary>
public sealed class KodListesiTests
{
    [Fact]
    public void Kodlar_TekrarEtmez_HaneleriTamdir()
    {
        Denetle(TerminationReasons.All, 2, TerminationReasons.Contains);
        Denetle(InsuranceIncentives.All, 5, InsuranceIncentives.Contains);

        static void Denetle(IReadOnlyList<NamedCode> liste, int hane, Func<string, bool> var)
        {
            liste.Select(k => k.Code).Should().OnlyHaveUniqueItems()
                .And.OnlyContain(k => k.Length == hane && k.All(char.IsAsciiDigit) && var(k));
            liste.Should().OnlyContain(k => k.Name.Length > 0);
        }
    }

    /// <summary>Boş numaralar SGK listesinde de yoktur; biri yanlışlıkla eklenirse bildirim reddedilir.</summary>
    [Fact]
    public void AyrilisNedenleri_SgkListesiKadardir()
    {
        var beklenen = Enumerable.Range(1, 50).Except([6, 7]).Select(k => k.ToString("00"));

        TerminationReasons.All.Select(k => k.Code).Should().Equal(beklenen);
    }

    /// <summary>SGK "Sigorta Primi Teşvikleri 2026" listesindeki 18 numara ve Ekipzen'in "teşvik yok" işareti.</summary>
    [Fact]
    public void TesvikNumaralari_SgkListesiKadardir() =>
        InsuranceIncentives.All.Select(k => k.Code).Should().BeEquivalentTo(
            "00000", "05510", "06111", "14857", "15921", "05746", "15746", "02828", "03294", "06486", "16322", "26322", "25510",
            "09903", "19903", "29903", "39903", "25225", "55225");

    /// <summary>Engellilik, teşvik ve ayrılış nedeni günlüğe kayıtların metniyle de düşmez.</summary>
    [Fact]
    public void KayitlarinMetni_SaglikBilgisiTasimaz()
    {
        var durum = new PayrollStatusValues(InsuranceStatus.Other, "14857", DisabilityDegree.First, true);

        string[] metinler =
        [
            $"{durum}", $"{new PayrollStatusDto(new(2026, 1, 1), [1], true, durum)}",
            $"{new SavePayrollStatusCommand(1, new(2026, 1, 1), null, durum)}",
            $"{new Ekipzen.Application.Features.Personnel.PastEmploymentDto(1, default, default, "28", null, null, null, null, null)}",
            $"{new Ekipzen.Application.Features.Personnel.CorrectPastReasonCommand(1, 1, [], "28")}",
        ];

        metinler.Should().OnlyContain(m => !m.Contains("14857") && !m.Contains("First") && !m.Contains("28"));
    }
}
