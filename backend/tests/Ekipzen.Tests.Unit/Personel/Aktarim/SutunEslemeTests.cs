using Ekipzen.Application.Features.Personnel.Import;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Personel.Aktarim;

/// <summary>Kabul ölçütü: başlıklar bilinen adlara göre kendiliğinden eşlenir, tanınmayan boş kalır.</summary>
public sealed class SutunEslemeTests
{
    [Theory]
    [InlineData("T.C. KİMLİK NO", ImportField.NationalId)]
    [InlineData("TC Kimlik Numarası", ImportField.NationalId)]
    [InlineData("tckn", ImportField.NationalId)]
    [InlineData("İŞE GİRİŞ TARİHİ", ImportField.HireDate)]
    [InlineData("ISE GIRIS TARIHI", ImportField.HireDate)]
    [InlineData("İşe giriş\ntarihi (gg.aa.yyyy) *", ImportField.HireDate)]
    [InlineData("işe_giriş", ImportField.HireDate)]
    [InlineData("ADI SOYADI", ImportField.FullName)]
    [InlineData("Personelin Adı-Soyadı", ImportField.FullName)]
    [InlineData("E-Posta", ImportField.Email)]
    [InlineData("I\u0307ban", ImportField.Iban)]
    [InlineData("SGK Meslek Kodu", ImportField.OccupationCode)]
    [InlineData("KANUN NO", ImportField.Incentive)]
    [InlineData("İşten Çıkış Nedeni", ImportField.TerminationReason)]
    [InlineData("Net Ücret", null)]
    [InlineData("Durum", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Baslik_YazimFarkiylaTaninir(string? baslik, ImportField? beklenen) =>
        ColumnMatcher.Match(baslik).Should().Be(beklenen);

    [Fact]
    public void EkrandakiAlanAdlari_BaslikOlarakTaninir()
    {
        string[] adlar =
        [
            "Ad", "Soyad", "Ad soyad", "TC kimlik no", "Doğum tarihi", "Cinsiyet", "Öğrenim durumu", "Telefon", "E-posta", "Adres",
            "Acil durumda aranacak kişi", "Acil durum telefonu", "İşe giriş tarihi", "İşten ayrılış tarihi",
            "SGK ayrılış nedeni", "Görev", "Bölüm", "SGK meslek kodu", "Sözleşme türü", "Çalışma şekli", "IBAN", "Sigorta durumu",
            "Teşvik kanun no", "Engellilik derecesi", "Asgari ücret istisnası",
        ];

        adlar.Select(ColumnMatcher.Match).Should().BeEquivalentTo(Enum.GetValues<ImportField>().Cast<ImportField?>());
    }

    [Fact]
    public void AyniAlanaUyanIkiSutundan_IlkiSecilir() =>
        ColumnMatcher.MatchAll(["Telefon", "Cep Telefonu"]).Should().Equal(ImportField.Phone, null);

    [Fact]
    public void AdVeSoyad_AyriSutunlardaVarsa_BirlesikSutunaTercihEdilir()
    {
        ColumnMatcher.MatchAll(["Personel", "Ad", "Soyad"]).Should().Equal(null, ImportField.FirstName, ImportField.LastName);
        ColumnMatcher.MatchAll(["Ad", "Ad Soyad"]).Should().Equal(null, ImportField.FullName);
        ColumnMatcher.MatchAll(["Ad", "Net Ücret"]).Should().Equal(ImportField.FirstName, null);
    }
}
