using System.Reflection;
using System.Runtime.CompilerServices;
using FluentAssertions;
using MediatR;

namespace Ekipzen.Tests.Unit.Mimari;

/// <summary>
/// Kişinin onayladığı ekranın özetini taşıyan istek, metne çevrilince onu yazmaz: istekler en ayrıntılı günlüğe metin olarak düşer.
/// </summary>
public sealed class OzetGunlugeYazilmazTests
{
    [Fact]
    public void OzetTasiyanIstek_MetnindeOnuYazmaz()
    {
        var ozetler = Assembly.Load(EkipzenDerlemeleri.Application).GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.IsAssignableTo(typeof(IBaseRequest)))
            .SelectMany(t => t.GetProperties().Where(p => p.Name.Contains("Fingerprint", StringComparison.Ordinal)))
            .ToList();
        ozetler.Should().HaveCountGreaterThanOrEqualTo(3, "kapanış, bordro onayı ve hatırlatma özet taşır");

        foreach (var ozet in ozetler)
        {
            var istek = RuntimeHelpers.GetUninitializedObject(ozet.ReflectedType!);
            ozet.SetValue(istek, "gizli-ozet");

            istek.ToString().Should().NotContain("gizli-ozet", ozet.ReflectedType!.Name);
        }
    }
}
