using Ekipzen.Application.Features.Leave;
using Ekipzen.Domain.Leave;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Izin;

public sealed class IzinFormuTests
{
    private static readonly LeaveDetails Izin = new()
    {
        Type = "annual", StartDate = new DateOnly(2026, 10, 26), EndDate = new DateOnly(2026, 11, 1),
    };

    private static readonly LeaveAdjustment Acilis = new()
    {
        Kind = LeaveMovementKind.Opening, Date = new DateOnly(2025, 12, 31), Days = 12.5m,
    };

    [Fact]
    public void GecerliIzinVeAcilis_KabulEdilir()
    {
        new LeaveDetailsValidator().Validate(Izin).Errors.Should().BeEmpty();
        Denetle(Acilis).Should().BeEmpty();
        Denetle(Acilis with { Days = -3 }).Should().BeEmpty("avans kullanmış kişinin açılışı eksidir");
        Denetle(Acilis with { Days = 0 }).Should().BeEmpty();
        Denetle(Acilis with { Kind = LeaveMovementKind.Adjustment, Note = "Sözleşme eki" }).Should().BeEmpty();
    }

    [Fact]
    public void EksikVeyaTutarsizIzin_AlaniylaReddedilir()
    {
        Alanlar(new LeaveDetails()).Should().BeEquivalentTo("Type", "StartDate", "EndDate");
        Alanlar(Izin with { Type = "uydurma" }).Should().Equal("Type");
        Alanlar(Izin with { EndDate = Izin.StartDate!.Value.AddDays(-1) }).Should().Equal("EndDate");
        Alanlar(Izin with { EndDate = Izin.StartDate!.Value.AddDays(729) }).Should().BeEmpty();
        Alanlar(Izin with { EndDate = Izin.StartDate!.Value.AddDays(730) }).Should().Equal("EndDate");
        Alanlar(Izin with { StartDate = new DateOnly(1999, 1, 1), EndDate = new DateOnly(1999, 1, 1) }).Should().Equal("StartDate");
        Alanlar(Izin with { Note = new string('a', 501) }).Should().Equal("Note");

        static IEnumerable<string> Alanlar(LeaveDetails izin) =>
            new LeaveDetailsValidator().Validate(izin).Errors.Select(h => h.PropertyName).Distinct();
    }

    [Fact]
    public void GecersizHareket_AlaniylaReddedilir()
    {
        Denetle(new LeaveAdjustment()).Should().BeEquivalentTo("Kind", "Date", "Days");
        Denetle(Acilis with { Kind = LeaveMovementKind.Usage }).Should().Equal(["Kind"], "kullanımı yalnız onay yazar");
        Denetle(Acilis with { Date = new DateOnly(2100, 1, 1) }).Should().Equal("Date");
        Denetle(Acilis with { Days = 1.25m }).Should().Equal("Days");
        Denetle(Acilis with { Days = 1000 }).Should().Equal("Days");
        Denetle(Acilis with { Kind = LeaveMovementKind.Adjustment, Days = 0 }).Should().BeEquivalentTo("Days", "Note");
    }

    /// <summary>Kayıtların kendi metni günlüğe düşebilir; tür, not ve gerekçe sağlık bilgisi taşıyabilir.</summary>
    [Fact]
    public void Metinleri_TurVeNotuGostermez()
    {
        var komut = new CreateLeaveCommand(1, Guid.Empty, Izin with { Type = "sick", Note = "Ameliyat" });
        var iptal = new CloseLeaveCommand(1, 1, [1], LeaveClosing.Cancel) { Reason = "Ameliyat" };

        var talep = new LeaveRequestDto(1, [1], Izin with { Type = "maternity" }, LeaveRequestStatus.Rejected, null, LegalLimit: 168, "Ameliyat");
        var satir = new LeaveEntryDto(default, LeaveMovementKind.Adjustment, 1, 1, null, null, "Ameliyat");

        $"{komut} {iptal} {Acilis with { Note = "Ameliyat" }}".Should().NotContainAny("sick", "Ameliyat");
        $"{talep} {new CompanyLeaveDto(1, "Ayşe", "Yılmaz", talep)} {satir}".Should().NotContainAny("maternity", "168", "Ameliyat");
    }

    [Fact]
    public void HaftalikDuzen_KanundakiSinirlarlaDenetlenir()
    {
        Hatalar(Hafta(540)).Should().BeEmpty("beş gün dokuz saat tam 45 saattir");
        Hatalar(Hafta(541)).Should().ContainSingle().Which.Should().Contain("45 saat");
        Hatalar(Hafta(661, calisilan: 1)).Should().ContainSingle().Which.Should().Contain("11 saat");
        Hatalar(Hafta(0)).Should().ContainSingle().Which.Should().Contain("boş bırakılamaz");
        Hatalar(Hafta(300, calisilan: 7)).Should().ContainSingle().Which.Should().Contain("hafta tatili");
        Hatalar(Hafta(540, calisilan: 0)).Should().ContainSingle().Which.Should().Contain("çalışma günü");
        Hatalar(Hafta(540)[..6]).Should().ContainSingle().Which.Should().Contain("yedi günü");
        Hatalar([.. Hafta(540)[..6], Hafta(540)[0]]).Should().ContainSingle().Which.Should().Contain("yedi günü");
        Hatalar([null!, .. Hafta(540)[..6]]).Should().ContainSingle().Which.Should().Contain("yedi günü");

        static IEnumerable<string> Hatalar(WorkDay[] hafta) =>
            new WorkWeekValidator().Validate(hafta).Errors.Select(h => h.ErrorMessage);
    }

    private static WorkDay[] Hafta(int dakika, int calisilan = 5) =>
        [.. new[] { 1, 2, 3, 4, 5, 6, 0 }.Select((gun, sira) => sira < calisilan
            ? new WorkDay((DayOfWeek)gun, DayKind.Work, dakika)
            : new WorkDay((DayOfWeek)gun, DayKind.WeeklyRest, 0))];

    private static IEnumerable<string> Denetle(LeaveAdjustment hareket) =>
        new LeaveAdjustmentValidator(TimeProvider.System).Validate(hareket).Errors.Select(h => h.PropertyName).Distinct();
}
