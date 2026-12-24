using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Auth;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Ekipzen.Tests.Integration.Kimlik;

/// <summary>
/// Kişinin telefonundaki doğrulama uygulaması. Kodu üretimden bağımsız olarak RFC 6238'e göre hesaplar;
/// sunucu yaygın uygulamalarla uyuşmazsa testler düşer.
/// </summary>
/// <remarks>Identity kodu gerçek saatle denetler, <see cref="AyarliSaat"/> buradaki saati etkilemez.</remarks>
public sealed class DogrulamaUygulamasi(TwoFactorSetup kurulum)
{
    private const int AdimSaniyesi = 30;
    private long _sonAdim;

    public TwoFactorSetup Kurulum { get; } = kurulum;

    private static long SuAnkiAdim => DateTimeOffset.UtcNow.ToUnixTimeSeconds() / AdimSaniyesi;

    /// <summary>
    /// Daha önce verilmemiş, sunucunun kabul edeceği bir kod. Sunucu komşu adımları da kabul ettiği için
    /// çoğu zaman beklemez.
    /// </summary>
    public async Task<string> KodAsync()
    {
        while (_sonAdim >= SuAnkiAdim + 2)
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
        }

        _sonAdim = Math.Max(_sonAdim + 1, SuAnkiAdim - 1);
        return Hesapla(_sonAdim);
    }

    /// <summary>Yakın adımların hiçbirine denk gelmeyen kodlar.</summary>
    public IEnumerable<string> YanlisKodlar()
    {
        var gecerli = Enumerable.Range(-5, 11).Select(fark => Hesapla(SuAnkiAdim + fark)).ToHashSet();
        return Enumerable.Range(0, 1_000_000)
            .Select(sayi => sayi.ToString("D6", CultureInfo.InvariantCulture))
            .Where(kod => !gecerli.Contains(kod));
    }

    public static UserSession Oturum(AuthResponse yanit) =>
        new(yanit.User.Id, Guid.Parse(new JsonWebToken(yanit.AccessToken).GetClaim("sid").Value));

    private string Hesapla(long adim)
    {
        var sayac = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(sayac, adim);
#pragma warning disable CA5350 // RFC 6238 ve yaygın uygulamalar HMAC-SHA1 kullanır.
        var ozet = HMACSHA1.HashData(Base32Coz(Kurulum.SharedKey), sayac);
#pragma warning restore CA5350
        var kod = BinaryPrimitives.ReadInt32BigEndian(ozet.AsSpan(ozet[^1] & 0x0F)) & 0x7FFFFFFF;
        return (kod % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static byte[] Base32Coz(string metin)
    {
        var baytlar = new List<byte>();
        var (biriken, bit) = (0, 0);
        foreach (var harf in metin)
        {
            biriken = (biriken << 5) | "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(harf);
            bit += 5;
            if (bit >= 8)
            {
                bit -= 8;
                baytlar.Add((byte)(biriken >> bit));
                biriken &= (1 << bit) - 1;
            }
        }

        return [.. baytlar];
    }
}
