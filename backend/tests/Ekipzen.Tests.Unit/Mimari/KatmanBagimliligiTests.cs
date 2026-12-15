using System.Reflection;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Mimari;

public sealed class KatmanBagimliligiTests
{
    [Theory]
    [InlineData(EkipzenDerlemeleri.Domain, new string[0])]
    [InlineData(EkipzenDerlemeleri.Application, new[] { EkipzenDerlemeleri.Domain })]
    [InlineData(EkipzenDerlemeleri.Infrastructure, new[] { EkipzenDerlemeleri.Domain, EkipzenDerlemeleri.Application })]
    public void Katman_YalnizIzinVerilenEkipzenDerlemelerineBasvurur(string derleme, string[] izinliler)
    {
        var basvurulanlar = Assembly.Load(derleme).GetReferencedAssemblies()
            .Select(ad => ad.Name!)
            .Where(ad => ad.StartsWith("Ekipzen.", StringComparison.Ordinal));

        basvurulanlar.Should().BeSubsetOf(izinliler, $"{derleme} katman kuralını bozmamalı");
    }
}
