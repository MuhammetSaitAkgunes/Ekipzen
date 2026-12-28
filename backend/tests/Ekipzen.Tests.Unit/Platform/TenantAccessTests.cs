using Ekipzen.Domain.Platform;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Platform;

public sealed class TenantAccessTests
{
    private const string Kisi = "kisi-1";
    private const int Firma = 12;
    private static readonly DateOnly OnayTarihi = new(2026, 12, 24);
    private static readonly DateTime Simdi = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MusavirErisimi_OnayVerenKisiYoksa_Acilmaz(string? onayVeren)
    {
        var ac = () => TenantAccess.ForAdvisor(Kisi, Firma, onayVeren!, OnayTarihi, Simdi);

        ac.Should().Throw<ArgumentException>().WithParameterName("consentGivenBy");
    }

    [Fact]
    public void MusavirErisimi_OnayTarihiYoksa_Acilmaz()
    {
        var ac = () => TenantAccess.ForAdvisor(Kisi, Firma, "Ayşe Yılmaz", default, Simdi);

        ac.Should().Throw<ArgumentException>().WithParameterName("consentDate");
    }

    [Fact]
    public void MusavirErisimi_OnaylaAcilir_VeOnayiTasir()
    {
        var erisim = TenantAccess.ForAdvisor(Kisi, Firma, " Ayşe Yılmaz ", OnayTarihi, Simdi);

        erisim.Role.Should().Be(AccessRole.Advisor);
        erisim.ConsentGivenBy.Should().Be("Ayşe Yılmaz");
        erisim.ConsentDate.Should().Be(OnayTarihi);
        erisim.RevokedAtUtc.Should().BeNull();
    }

    [Fact]
    public void CalisanErisimi_PersoneliVeAcaniTasir_BunlarsizAcilmaz()
    {
        var erisim = TenantAccess.ForEmployee(Kisi, Firma, 7, Simdi, "yetkili-1");
        var personelsiz = () => TenantAccess.ForEmployee(Kisi, Firma, 0, Simdi, "yetkili-1");
        var acansiz = () => TenantAccess.ForEmployee(Kisi, Firma, 7, Simdi, " ");

        (erisim.Role, erisim.EmployeeId, erisim.GrantedByUserId).Should().Be((AccessRole.Employee, 7, "yetkili-1"));
        personelsiz.Should().Throw<ArgumentException>();
        acansiz.Should().Throw<ArgumentException>();
    }

    /// <summary>Firmanın verisine giren roller tek tek sayılır; yeni rol kendiliğinden bu alana girmez.</summary>
    [Fact]
    public void FirmaAlani_YalnizYetkiliVeMusavireAciktir()
    {
        AccessArea.Company.Roles().Should().BeEquivalentTo([AccessRole.CompanyAdmin, AccessRole.Advisor]);
        AccessArea.Self.Roles().Should().Equal(AccessRole.Employee);
    }

    [Fact]
    public void KapatilanErisim_IlkKapanisZamaniniKorur()
    {
        var erisim = TenantAccess.ForCompanyAdmin(Kisi, Firma, Simdi);

        erisim.Revoke(Simdi.AddDays(1));
        erisim.Revoke(Simdi.AddDays(2));

        erisim.RevokedAtUtc.Should().Be(Simdi.AddDays(1));
    }
}
