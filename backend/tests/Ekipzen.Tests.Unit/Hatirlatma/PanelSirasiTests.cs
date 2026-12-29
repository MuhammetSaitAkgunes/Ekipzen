using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Reminders;
using Ekipzen.Domain.Platform;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Hatirlatma;

/// <summary>Panelin sırası: acil olan üstte. Firmalar uydurmadır.</summary>
public sealed class PanelSirasiTests
{
    private static readonly DateOnly Kasim = new(2026, 11, 1);

    [Fact]
    public async Task AcilOlanUstte_EsitlerAdaGore_OkunamayanSonda()
    {
        var panel = await PanelAsync(
            Firma("A okunamayan", null),
            Firma("B rahat", Is()),
            Firma("C bir eksik", Is(eksik: 1)),
            Firma("D üç eksik", Is(eksik: 3)),
            Firma("E süresi dolan", Is(dolan: 1)),
            Firma("F onayımı bekliyor", Is(onay: 1)),
            Firma("G bir ay", Is(ay: 1)),
            Firma("H iki ay", Is(ay: 2)),
            Firma("I bir ay", Is(ay: 1)),
            Firma("J bir ay, eksik", Is(ay: 1, eksik: 1)),
            Firma("K rahat", Is()));

        panel.Select(f => f.Name[0]).Should().Equal('H', 'J', 'G', 'I', 'F', 'E', 'D', 'C', 'B', 'K', 'A');
        panel[^1].Status.Should().BeNull();
    }

    /// <summary>Tutarları yayımlanmamış ayın bordrosu müşavirin yapabileceği bir iş değildir; firmayı öne almaz.</summary>
    [Fact]
    public async Task HesaplanamayanAyinOnayi_FirmayiOneAlmaz()
    {
        var bekleyen = Is(eksik: 1) with { Payrolls = [] };
        var hesaplanamayan = Is() with { Payrolls = [new AwaitedPayroll(Kasim, CanBeCalculated: false)] };

        (await PanelAsync(Firma("A", hesaplanamayan), Firma("B", bekleyen))).Select(f => f.Name).Should().Equal("B", "A");
    }

    [Fact]
    public async Task KisininYetkilisiOlduguFirma_PaneldeYoktur()
    {
        var kendi = Firma("Kendi firması", Is(ay: 3), AccessRole.CompanyAdmin);

        (await PanelAsync(kendi, Firma("Müşterisi", Is()))).Select(f => f.Name).Should().Equal("Müşterisi");
    }

    /// <summary>Bordro onayı müşavirin kendi işidir, firmaya hatırlatılmaz.</summary>
    [Fact]
    public async Task YalnizBordroOnayiBekleyen_FirmayaHatirlatilmaz()
    {
        (await PanelAsync(Firma("A", Is(onay: 1)))).Single().Status!.ConcernsCompany.Should().BeFalse();
        (await PanelAsync(Firma("A", Is(eksik: 1)))).Single().Status!.ConcernsCompany.Should().BeTrue();
    }

    private static Task<IReadOnlyList<PanelCompanyDto>> PanelAsync(params CompanyReading<CompanyStatus>[] firmalar) =>
        new GetAdvisorPanelQueryHandler(new HazirFirmalar(firmalar)).Handle(new GetAdvisorPanelQuery(), CancellationToken.None);

    private static CompanyReading<CompanyStatus> Firma(string ad, PendingWork? bekleyen, AccessRole rol = AccessRole.Advisor) => new(
        new AccessibleCompany { Id = ad[0], Name = ad, Role = rol }, bekleyen is not null,
        bekleyen is null ? null : new CompanyStatus(bekleyen, LastReminder: null));

    private static PendingWork Is(int ay = 0, int onay = 0, int dolan = 0, int eksik = 0) => new(
        [.. Enumerable.Range(0, ay).Select(no => new AwaitedMonth(Kasim.AddMonths(-no), IsReopened: false))],
        [.. Enumerable.Range(1, dolan).Select(no => new PendingDocument(no, "Uydurma Kişi", "driving_license", Kasim))],
        [.. Enumerable.Range(1, eksik).Select(no => new PendingDocument(no, "Uydurma Kişi", "identity_card"))],
        [.. Enumerable.Range(0, onay).Select(no => new AwaitedPayroll(Kasim.AddMonths(-no), CanBeCalculated: true))]);

    private sealed class HazirFirmalar(IReadOnlyList<CompanyReading<CompanyStatus>> firmalar) : IAccessibleCompanies
    {
        public Task<IReadOnlyList<ListedCompany>> ListAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<CompanyReading<TResult>>> ReadAsync<TService, TResult>(
            Func<TService, CancellationToken, Task<TResult>> read, CancellationToken cancellationToken)
            where TService : notnull => Task.FromResult((IReadOnlyList<CompanyReading<TResult>>)firmalar);
    }
}
