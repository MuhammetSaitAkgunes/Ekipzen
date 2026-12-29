using System.Net;
using Ekipzen.Application.Features.Personnel.Occupations;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Integration.Personel;

/// <summary>Meslek kodu araması. Kodlar ve meslekler uydurmadır.</summary>
public sealed partial class PersonelTests
{
    /// <summary>Ekran bu biçimi okur; alan adı değişirse ekranın testleri bunu göremez.</summary>
    [Fact]
    public async Task MeslekAramasi_EkraninOkuduguBicimdeDoner()
    {
        await using var uygulama = fikstur.Kimlik.YeniUygulama(servisler: s => s.AddSingleton(
            OccupationList.Read(new StringReader("9901.01\tIşık Şefi\n9901.02\tSahne Dekorcusu"))));
        var ofis = (await OrtakOfisAsync()) with { Uygulama = uygulama };

        (await OkuAsync("?ara=" + Uri.EscapeDataString("şefi IŞIK"))).Should().Be("""{"items":[{"code":"9901.01","name":"Işık Şefi"}],"total":1}""");
        (await OkuAsync("")).Should().EndWith("\"total\":2}");
        (await ofis.MeslekAraAsync("?ara=" + new string('a', 101))).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        async Task<string> OkuAsync(string sorgu)
        {
            var yanit = await ofis.MeslekAraAsync(sorgu);
            yanit.StatusCode.Should().Be(HttpStatusCode.OK);
            return await yanit.Content.ReadAsStringAsync();
        }
    }

    /// <summary>Listede olmayan kod da kaydedilir: SGK listeye kod ekler, eldeki dosya geride kalabilir.</summary>
    [Fact]
    public async Task ListedeOlmayanMeslekKodu_Kaydedilir()
    {
        var ofis = await OrtakOfisAsync();

        var kart = await ofis.EkleAsync(Ayse with { NationalId = null, OccupationCode = "9999.99" });

        kart.Employee.OccupationCode.Should().Be("9999.99");
    }
}
