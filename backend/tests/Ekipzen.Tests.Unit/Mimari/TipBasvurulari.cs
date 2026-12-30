using System.Reflection;
using System.Reflection.Emit;

namespace Ekipzen.Tests.Unit.Mimari;

/// <summary>
/// Hangi üretim tipinin hangi tipi kullandığını derlenmiş koddan okur. Kurucu parametresine bakmak
/// yetmez: servis, metot içinde de çözülebilir.
/// </summary>
internal static class TipBasvurulari
{
    private const BindingFlags Hepsi = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
        | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<short, OpCode> Komutlar = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(alan => (OpCode)alan.GetValue(null)!)
        .ToDictionary(komut => komut.Value);

    private static readonly ILookup<Type, Type> Kullananlar = EkipzenDerlemeleri.Hepsi
        .SelectMany(derleme => derleme.GetTypes())
        .SelectMany(tip => KullandigiTipler(tip).Select(kullanilan => (Kullanan: EnDis(tip), Kullanilan: kullanilan)))
        .Distinct()
        .ToLookup(cift => cift.Kullanilan, cift => cift.Kullanan);

    public static IEnumerable<string> Kullanan(Type hedef) =>
        Kullananlar[hedef].Where(tip => tip != hedef).Select(tip => tip.Name).Distinct();

    /// <summary>Bir metodu çağıran üretim tipleri; metodun kendi sınıfı sayılmaz.</summary>
    public static IEnumerable<string> Cagiran(MethodInfo hedef) => EkipzenDerlemeleri.Hepsi
        .SelectMany(derleme => derleme.GetTypes())
        .Where(tip => EnDis(tip) != hedef.DeclaringType && Metotlari(tip).SelectMany(GovdedekiUyeler).Contains(hedef))
        .Select(tip => EnDis(tip).Name)
        .Distinct();

    /// <summary>EF'in, değişiklik izleyicisine uğramadan yazan metotlarını (<c>ExecuteUpdate</c>, <c>ExecuteSql</c>…) çağıranlar.</summary>
    public static IEnumerable<string> DogrudanYazan() => EfCagiran("Execute");

    /// <summary>EF'in, adı böyle başlayan bir metodunu çağıranlar.</summary>
    public static IEnumerable<string> EfCagiran(string metotAdi) => EkipzenDerlemeleri.Hepsi
        .SelectMany(derleme => derleme.GetTypes())
        .Where(tip => Metotlari(tip).SelectMany(GovdedekiUyeler).OfType<MethodInfo>().Any(metot =>
            metot.Name.StartsWith(metotAdi, StringComparison.Ordinal)
            && metot.DeclaringType!.Namespace!.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)))
        .Select(tip => EnDis(tip).Name)
        .Distinct();

    /// <summary>Derleyicinin lambda ve async için ürettiği iç tipler, yazıldıkları sınıfa sayılır.</summary>
    private static Type EnDis(Type tip) => tip.DeclaringType is { } dis ? EnDis(dis) : tip;

    private static IEnumerable<Type> KullandigiTipler(Type tip)
    {
        var alanlar = tip.GetFields(Hepsi).Select(alan => alan.FieldType);

        return alanlar.Concat(Metotlari(tip).SelectMany(MetottakiTipler)).SelectMany(Parcalari);
    }

    private static IEnumerable<MethodBase> Metotlari(Type tip) =>
        tip.GetMethods(Hepsi).Cast<MethodBase>().Concat(tip.GetConstructors(Hepsi));

    private static IEnumerable<Type> MetottakiTipler(MethodBase metot) =>
        metot.GetParameters().Select(parametre => parametre.ParameterType)
            .Concat(GovdedekiUyeler(metot).SelectMany(UyedekiTipler));

    private static IEnumerable<Type> UyedekiTipler(MemberInfo uye) => uye switch
    {
        Type tip => [tip],
        MethodInfo { IsGenericMethod: true } metot => [metot.DeclaringType!, .. metot.GetGenericArguments()],
        _ => uye.DeclaringType is { } sahibi ? [sahibi] : [],
    };

    private static IEnumerable<Type> Parcalari(Type tip) =>
        tip.HasElementType ? Parcalari(tip.GetElementType()!)
        : tip.IsConstructedGenericType ? tip.GetGenericArguments().SelectMany(Parcalari).Append(tip.GetGenericTypeDefinition())
        : [tip];

    private static IEnumerable<MemberInfo> GovdedekiUyeler(MethodBase metot)
    {
        var il = metot.GetMethodBody()?.GetILAsByteArray() ?? [];
        var tipDegiskenleri = metot.DeclaringType!.GetGenericArguments();
        var metotDegiskenleri = metot.IsGenericMethod ? metot.GetGenericArguments() : [];

        for (var i = 0; i < il.Length;)
        {
            var komut = il[i] == 0xFE ? Komutlar[(short)(0xFE00 | il[i + 1])] : Komutlar[il[i]];
            i += komut.Size;
            if (komut.OperandType is OperandType.InlineMethod or OperandType.InlineField
                or OperandType.InlineType or OperandType.InlineTok)
            {
                yield return metot.Module.ResolveMember(
                    BitConverter.ToInt32(il, i), tipDegiskenleri, metotDegiskenleri)!;
            }

            i += Uzunluk(komut.OperandType, il, i);
        }
    }

    private static int Uzunluk(OperandType tur, byte[] il, int konum) => tur switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, konum)),
        _ => 4,
    };
}
