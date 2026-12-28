using System.Reflection;
using Ekipzen.Application.Features.Auth;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Kimlik;

public sealed class IstekMetniTests
{
    private static readonly string[] Gizliler = ["Password", "Token", "Code", "Key", "Uri"];

    /// <summary>Kaydın metin hali günlüğe düşebilir; yeni yazılan kayıt da bu kurala uyar.</summary>
    [Fact]
    public void ParolaYaDaAnahtarTasiyanKayit_MetnindeOnuYazmaz()
    {
        var kayitlar = typeof(LoginCommand).Assembly.GetTypes()
            .Where(t => t.Namespace == typeof(LoginCommand).Namespace && t.GetMethod("<Clone>$") is not null)
            .Select(Doldur).ToList();

        kayitlar.Should().HaveCountGreaterThan(10);
        kayitlar.Where(k => k.ToString()!.Contains("gizli-deger")).Select(k => k.GetType().Name).Should().BeEmpty();
    }

    private static object Doldur(Type tur)
    {
        var kurucu = tur.GetConstructors(BindingFlags.Public | BindingFlags.Instance).MaxBy(k => k.GetParameters().Length)!;
        return kurucu.Invoke([.. kurucu.GetParameters().Select(p => Deger(p))]);
    }

    private static object? Deger(ParameterInfo alan) =>
        alan.ParameterType == typeof(string) ? Gizliler.Any(alan.Name!.Contains) ? "gizli-deger" : "deger"
        : alan.ParameterType.IsValueType ? Activator.CreateInstance(alan.ParameterType)
        : Doldur(alan.ParameterType);
}
