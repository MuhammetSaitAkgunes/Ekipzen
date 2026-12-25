using ClosedXML.Excel;

namespace Ekipzen.Tests.Unit.Personel.Aktarim;

/// <summary>Testlerin Excel dosyası. Değerler verilen türde yazılır: metin metin, sayı sayı, tarih tarih kalır.</summary>
public static class DenemeDosyasi
{
    public static readonly string[] Basliklar = ["Adı", "Soyadı", "T.C. Kimlik No", "İşe Giriş Tarihi", "IBAN"];

    public static byte[] Uret(params object?[][] satirlar) => Uret(kitap => Yaz(kitap.AddWorksheet("Personel"), 1, satirlar));

    public static byte[] Uret(Action<XLWorkbook> doldur)
    {
        using var kitap = new XLWorkbook();
        doldur(kitap);
        using var dosya = new MemoryStream();
        kitap.SaveAs(dosya);
        return dosya.ToArray();
    }

    public static void Yaz(IXLWorksheet sayfa, int ilkSatir, params object?[][] satirlar)
    {
        for (var s = 0; s < satirlar.Length; s++)
        {
            for (var k = 0; k < satirlar[s].Length; k++)
            {
                sayfa.Cell(ilkSatir + s, k + 1).Value = XLCellValue.FromObject(satirlar[s][k]);
            }
        }
    }
}
