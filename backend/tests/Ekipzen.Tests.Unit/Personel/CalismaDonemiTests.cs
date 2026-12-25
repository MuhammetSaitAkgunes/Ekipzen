using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Personnel;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Personel;

public sealed class CalismaDonemiTests
{
    /// <summary>Biten dönem 5 Ocak - 30 Haziran 2024. Hangi yeni tarihler onu düzeltir, hangileri yok eder?</summary>
    [Theory]
    [InlineData("2024-01-05", "2024-06-30", false)]
    [InlineData("2023-01-05", "2024-06-30", false)]
    [InlineData("2024-01-05", "2024-07-30", false)]
    [InlineData("2024-06-30", "2024-07-30", false)]
    [InlineData("2023-01-05", "2024-01-05", false)]
    [InlineData("2024-01-05", "2024-07-31", true)]
    [InlineData("2024-01-05", "2026-06-30", true)]
    [InlineData("2024-01-05", null, true)]
    [InlineData("2025-02-01", null, true)]
    [InlineData("2024-07-01", "2024-08-01", true)]
    [InlineData("2023-01-05", "2024-01-04", true)]
    public void BitenDonemiYokEden_Tarihler_Ayirt_Edilir(string giris, string? ayrilis, bool yokEder)
    {
        var personel = Personel(new DateOnly(2024, 6, 30));

        personel.ErasesFinishedEmployment(DateOnly.Parse(giris), ayrilis is null ? null : DateOnly.Parse(ayrilis))
            .Should().Be(yokEder);
    }

    [Fact]
    public void Calisanin_BitenDonemiYoktur()
    {
        var personel = Personel(ayrilis: null);

        personel.ErasesFinishedEmployment(new DateOnly(2026, 1, 1), null).Should().BeFalse();
        personel.Invoking(p => p.KeepFinishedEmployment(Guid.NewGuid(), DateTime.UtcNow, "x"))
            .Should().Throw<InvalidOperationException>();
    }

    /// <summary>
    /// Karta eklenen her alan için karar verilmeli: kişiye mi ait, döneme mi? Döneme aitse
    /// <see cref="PastEmployment"/> içinde de olmalı, yoksa yeniden işe alırken kaybolur.
    /// </summary>
    [Fact]
    public void KarttakiHerAlan_YaKisiyeYaDoneme_Aittir()
    {
        string[] kisiye =
        [
            "FirstName", "LastName", "NationalId", "BirthDate", "EducationLevel", "Phone", "Email", "Address",
            "EmergencyContactName", "EmergencyContactPhone", "Iban",
        ];
        string[] kayda = ["Id", "TenantId", "EmployeeId", "RehireRequestId", "CreatedAtUtc", "CreatedByUserId"];

        var doneme = Alanlar(typeof(PastEmployment)).Except(kayda);

        Alanlar(typeof(EmployeeCard)).Should().BeEquivalentTo(kisiye.Concat(doneme));
    }

    private static IEnumerable<string> Alanlar(Type tur) => tur.GetProperties().Select(p => p.Name);

    private static Employee Personel(DateOnly? ayrilis) => new()
    {
        CreationRequestId = Guid.NewGuid(),
        CreatedAtUtc = DateTime.UtcNow,
        CreatedByUserId = "x",
        HireDate = new DateOnly(2024, 1, 5),
        TerminationDate = ayrilis,
    };
}
