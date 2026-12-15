using System.Reflection;

namespace Ekipzen.Tests.Unit.Mimari;

/// <summary>Mimari testlerin denetlediği üretim derlemeleri.</summary>
internal static class EkipzenDerlemeleri
{
    public const string Domain = "Ekipzen.Domain";
    public const string Application = "Ekipzen.Application";
    public const string Infrastructure = "Ekipzen.Infrastructure";
    public const string Api = "Ekipzen.Api";

    public static IReadOnlyList<Assembly> Hepsi { get; } =
        [Assembly.Load(Domain), Assembly.Load(Application), Assembly.Load(Infrastructure), Assembly.Load(Api)];
}
