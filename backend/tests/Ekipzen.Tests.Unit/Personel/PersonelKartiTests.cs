using Ekipzen.Application;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Personnel;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Tests.Unit.Personel;

/// <summary>Kartın kuralları. Numaralar uydurmadır, yalnız sağlama kuralına uyarlar.</summary>
public sealed class PersonelKartiTests
{
    private static readonly EmployeeCard Gecerli = new()
    {
        FirstName = "Ayşe",
        LastName = "Yılmaz",
        HireDate = new DateOnly(2026, 1, 5),
    };

    private readonly IValidator<EmployeeCard> _kurallar;

    public PersonelKartiTests()
    {
        var servisler = new ServiceCollection().AddApplication();
        servisler.AddSingleton<TimeProvider>(new SabitSaat());
        _kurallar = servisler.BuildServiceProvider().GetRequiredService<IValidator<EmployeeCard>>();
    }

    [Theory]
    [InlineData("11111111110", true)]
    [InlineData("10000000146", true)]
    [InlineData("99999999990", true)]
    [InlineData("11111111111", false)]
    [InlineData("10000000164", false)]
    [InlineData("01111111110", false)]
    [InlineData("1111111111", false)]
    [InlineData("111111111100", false)]
    [InlineData("1111111111a", false)]
    [InlineData("١١١١١١١١١١٠", false)]
    public void TcKimlikNumarasi_SaglamasiylaDenetlenir(string numara, bool gecerli) =>
        IdentityNumbers.IsNationalId(numara).Should().Be(gecerli);

    [Theory]
    [InlineData("TR330006100519786457841326", true)]
    [InlineData("TR330006100519786457841327", false)]
    [InlineData("TR33000610051978645784132", false)]
    [InlineData("DE330006100519786457841326", false)]
    [InlineData("TR33000610051978645784132X", false)]
    public void Iban_SaglamasiylaDenetlenir(string iban, bool gecerli) =>
        IdentityNumbers.IsTurkishIban(iban).Should().Be(gecerli);

    [Fact]
    public void YalnizAdSoyadVeGirisTarihi_Yeter() => Hatalar(Gecerli).Should().BeEmpty();

    [Fact]
    public void BosKart_ZorunluAlanlariTurkceSoyler() =>
        _kurallar.Validate(new EmployeeCard()).Errors.Select(h => h.ErrorMessage).Should().Equal(
            "'Ad' boş olmamalı.", "'Soyad' boş olmamalı.", "İşe giriş tarihi yazılmalı.");

    [Fact]
    public void HataliAlanlar_KendiAdiylaReddedilir()
    {
        Hatalar(Gecerli with { NationalId = "12345678901" }).Should().Equal(nameof(EmployeeCard.NationalId));
        Hatalar(Gecerli with { Iban = "TR00" }).Should().Equal(nameof(EmployeeCard.Iban));
        Hatalar(Gecerli with { Phone = "yok" }).Should().Equal(nameof(EmployeeCard.Phone));
        Hatalar(Gecerli with { Email = "ayse" }).Should().Equal(nameof(EmployeeCard.Email));
        Hatalar(Gecerli with { OccupationCode = "2411" }).Should().Equal(nameof(EmployeeCard.OccupationCode));
        Hatalar(Gecerli with { BirthDate = SabitSaat.Bugun }).Should().Equal(nameof(EmployeeCard.BirthDate));
        Hatalar(Gecerli with { FirstName = new string('a', 101) }).Should().Equal(nameof(EmployeeCard.FirstName));
    }

    [Theory]
    [InlineData("0532 123 45 67")]
    [InlineData("0532.123.45.67")]
    [InlineData("+90 (262) 123-45-67")]
    [InlineData("0262 123 45 67 dahili 12")]
    [InlineData("0262 123 45 67 – DAHİLİ: 12")]
    [InlineData("0532 123 45 67 / 0533 123 45 67")]
    [InlineData("0532 123 45 67 (eşi)")]
    [InlineData("4441234")]
    public void Telefon_YazildigiGibiKabulEdilir(string numara) =>
        Hatalar(Gecerli with { Phone = numara, EmergencyContactPhone = numara }).Should().BeEmpty();

    /// <summary>Kaymış bir sütunun değeri telefona girmemeli; IBAN orada şifresiz dururdu.</summary>
    [Theory]
    [InlineData("yok")]
    [InlineData("123456")]
    [InlineData("TR330006100519786457841326")]
    [InlineData("5321234567@ornek.test")]
    [InlineData("0532 123 45 67 numaralı telefonun")]
    [InlineData("0532 123 45 67\uFFFE")]
    public void Telefon_NumaraOlmayanReddedilir(string deger) =>
        Hatalar(Gecerli with { Phone = deger, EmergencyContactPhone = deger })
            .Should().Equal(nameof(EmployeeCard.Phone), nameof(EmployeeCard.EmergencyContactPhone));

    [Theory]
    [InlineData("\uFFFE")]
    [InlineData("\uFFFF")]
    [InlineData("\0")]
    [InlineData("\uD800")]
    public void OkunamayanKarakter_MetinAlanlarindaReddedilir(string karakter)
    {
        var bozuk = $"a{karakter}b";

        Hatalar(Gecerli with
        {
            FirstName = bozuk, LastName = bozuk, Email = bozuk + "@ornek.test", Address = bozuk,
            EmergencyContactName = bozuk, JobTitle = bozuk, Department = bozuk,
        }).Should().BeEquivalentTo(
            nameof(EmployeeCard.FirstName), nameof(EmployeeCard.LastName), nameof(EmployeeCard.Email),
            nameof(EmployeeCard.Address), nameof(EmployeeCard.EmergencyContactName), nameof(EmployeeCard.JobTitle),
            nameof(EmployeeCard.Department));
    }

    /// <summary>TC ve IBAN yalnız kendi alanlarında şifrelenir; başka bir kutuda açık dururdu.</summary>
    [Theory]
    [InlineData("11111111110")]
    [InlineData("111 111 111 10")]
    [InlineData("1 Nolu Sok. 11111111110")]
    [InlineData("0555 000 00 00 11111111110")]
    [InlineData("TR330006100519786457841326")]
    [InlineData("33 0006 1005 1978 6457 8413 26")]
    public void SifresizAlanaYazilanTcYaDaIban_Reddedilir(string deger)
    {
        IdentityNumbers.AppearsIn(deger).Should().BeTrue();
        string[] alanlar =
        [
            nameof(EmployeeCard.FirstName), nameof(EmployeeCard.LastName), nameof(EmployeeCard.Address),
            nameof(EmployeeCard.EmergencyContactName), nameof(EmployeeCard.JobTitle), nameof(EmployeeCard.Department),
        ];
        Hatalar(Gecerli with
        {
            FirstName = deger, LastName = deger, Address = deger, EmergencyContactName = deger, JobTitle = deger, Department = deger,
        }).Should().BeEquivalentTo(alanlar);
        Hatalar(Gecerli with { Phone = "11111111110", EmergencyContactPhone = "33 0006 1005 1978 6457 8413 26" })
            .Should().Equal(nameof(EmployeeCard.Phone), nameof(EmployeeCard.EmergencyContactPhone));
    }

    /// <summary>Karta yeni bir metin alanı eklenince kural unutulmasın.</summary>
    [Fact]
    public void ButunAcikMetinAlanlari_TcYiReddeder()
    {
        // Bunlar şifreli durur; sicil no çoğu listede TC'nin kendisidir.
        string[] sifreliler = [nameof(EmployeeCard.NationalId), nameof(EmployeeCard.InsuranceNumber), nameof(EmployeeCard.BankAccountNumber)];
        var kart = Gecerli with { };
        var alanlar = typeof(EmployeeCard).GetProperties()
            .Where(alan => alan.PropertyType == typeof(string) && !sifreliler.Contains(alan.Name)).ToList();
        alanlar.ForEach(alan => alan.SetValue(kart, "11111111110"));

        Hatalar(kart).Should().BeEquivalentTo(alanlar.Select(alan => alan.Name));
    }

    /// <summary>On bir haneli yurt dışı numarası rastlantıyla TC sağlamasına uyabilir; başındaki artı onu ayırır.</summary>
    [Theory]
    [InlineData("05551112233")]
    [InlineData("5551112233")]
    [InlineData("+11111111110")]
    [InlineData("+1 111 111 1110")]
    [InlineData("0555 111 22 33 dahili 12")]
    [InlineData("+90 (212) 555-11-22")]
    [InlineData("11111111111")]
    [InlineData("Atatürk Cad. No: 111/11 D: 111 10 İzmit 41000")]
    public void OlaganNumara_TcSanilmaz(string deger) => IdentityNumbers.AppearsIn(deger).Should().BeFalse();

    [Fact]
    public void Tarihler_GirisIleriOlabilir_AyrilisOlamaz()
    {
        Hatalar(Gecerli with { HireDate = SabitSaat.Bugun.AddDays(1) }).Should().BeEmpty();
        Hatalar(Gecerli with { HireDate = SabitSaat.Bugun.AddYears(2) }).Should().Equal(nameof(EmployeeCard.HireDate));

        Hatalar(Gecerli with { TerminationDate = SabitSaat.Bugun }).Should().BeEmpty();
        Hatalar(Gecerli with { TerminationDate = SabitSaat.Bugun.AddDays(1) })
            .Should().Equal(nameof(EmployeeCard.TerminationDate));
        Hatalar(Gecerli with { TerminationDate = new DateOnly(2026, 1, 4) })
            .Should().Equal(nameof(EmployeeCard.TerminationDate));
    }

    /// <summary>Biçimi farklı yazılmış aynı kart aynı sayılır; tekrar gönderim bununla tanınır.</summary>
    /// <summary>Neden zorunlu değildir; yazılırsa SGK'nın listesinden ve ayrılış tarihiyle birlikte olur.</summary>
    [Fact]
    public void AyrilisNedeni_ListedenVeTarihiyleYazilir()
    {
        var ayrilan = Gecerli with { TerminationDate = SabitSaat.Bugun };

        Hatalar(ayrilan).Should().BeEmpty();
        TerminationReasons.All.SelectMany(neden => Hatalar(ayrilan with { TerminationReason = neden.Code })).Should().BeEmpty();
        foreach (var yanlis in new[] { "06", "3", "51", "istifa" })
        {
            Hatalar(ayrilan with { TerminationReason = yanlis }).Should().Equal(nameof(EmployeeCard.TerminationReason));
        }

        Hatalar(Gecerli with { TerminationReason = "03" }).Should().Equal(nameof(EmployeeCard.TerminationReason));
    }

    [Fact]
    public void Metinler_TekBicimeGetirilir()
    {
        var kart = Gecerli with
        {
            FirstName = "  Ays\u0327e   Nur ",
            NationalId = "111 111 111 10",
            Iban = "tr33 0006 1005 1978 6457 8413 26",
            Phone = " ",
        };

        kart.Should().Be(Gecerli with
        {
            FirstName = "Ayşe Nur",
            NationalId = "11111111110",
            Iban = "TR330006100519786457841326",
        });
    }

    /// <summary>Record'un üretilen metni bütün alanları yazardı.</summary>
    [Fact]
    public void KartinVeAramaninMetni_DegerTasimaz()
    {
        var kart = Gecerli with { NationalId = "11111111110", Iban = "TR330006100519786457841326" };

        new CreateEmployeeCommand(Guid.NewGuid(), kart).ToString().Should().NotContain("1111").And.NotContain("TR33");
        new EmployeeDto(1, [], kart, []).ToString().Should().NotContain("1111").And.NotContain("TR33");
        new SearchEmployeesQuery { Search = "11111111110" }.ToString().Should().NotContain("1111");
    }

    private IEnumerable<string> Hatalar(EmployeeCard kart) =>
        _kurallar.Validate(kart).Errors.Select(h => h.PropertyName).Distinct();

    /// <summary>UTC'de 24 Aralık akşamı, Türkiye'de 25 Aralık.</summary>
    private sealed class SabitSaat : TimeProvider
    {
        public static readonly DateOnly Bugun = new(2026, 12, 25);

        public override DateTimeOffset GetUtcNow() => new(2026, 12, 24, 22, 0, 0, TimeSpan.Zero);
    }
}
