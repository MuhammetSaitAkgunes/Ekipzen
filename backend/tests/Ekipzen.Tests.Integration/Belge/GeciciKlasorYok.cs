using System.Runtime.CompilerServices;

namespace Ekipzen.Tests.Integration.Belge;

/// <summary>
/// Çerçeve, bellek eşiğini aşan yüklemeyi geçici klasöre şifresiz yazar. Testlerde o klasör yoktur: eşiği
/// verilmemiş bir yükleme ucu büyük dosyada hata verir.
/// </summary>
internal static class GeciciKlasorYok
{
    [ModuleInitializer]
    internal static void Ayarla() =>
        Environment.SetEnvironmentVariable("ASPNETCORE_TEMP", Path.Combine(Path.GetTempPath(), "ekipzen-olmayan-klasor"));
}
