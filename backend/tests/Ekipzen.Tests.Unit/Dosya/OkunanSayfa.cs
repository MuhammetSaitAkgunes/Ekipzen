using System.Text;
using ExcelDataReader;

namespace Ekipzen.Tests.Unit.Dosya;

/// <summary>Üretilen dosyanın, bizim yazıcımızı hiç bilmeyen bir kitaplıkla geri okunmuş hali.</summary>
internal sealed record OkunanSayfa(string Ad, List<object?[]> Satirlar)
{
    public object? this[int satir, int sutun] => Satirlar[satir].ElementAtOrDefault(sutun);

    public static List<OkunanSayfa> Oku(byte[] dosya)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var okuyucu = ExcelReaderFactory.CreateReader(new MemoryStream(dosya));
        var sayfalar = new List<OkunanSayfa>();
        do
        {
            var satirlar = new List<object?[]>();
            while (okuyucu.Read())
            {
                satirlar.Add([.. Enumerable.Range(0, okuyucu.FieldCount).Select(okuyucu.GetValue)]);
            }

            sayfalar.Add(new OkunanSayfa(okuyucu.Name, satirlar));
        }
        while (okuyucu.NextResult());

        return sayfalar;
    }
}
