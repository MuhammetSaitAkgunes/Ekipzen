using FluentAssertions;

namespace Ekipzen.Tests.Unit.Mimari;

/// <summary>
/// Arşivden hasat edilen kodda kapsam dışı modüllerin kalıntısı kalmamalı. Bir tip ya da
/// namespace bu adları taşıyorsa ya kapsam dışı bir parça taşınmıştır ya da temizlik eksiktir.
/// Testi gevşetmek yerine kodu düzeltin (AGENTS.md, Kapsam kuralları).
/// </summary>
public sealed class HasatKalintisiYokTests
{
    private static readonly string[] KapsamDisiAdlar =
        ["Guidance", "Payroll", "Recruitment", "Candidate", "Compensation", "Settlement", "Offboarding"];

    [Fact]
    public void UretimDerlemelerinde_KapsamDisiModulAdiYok()
    {
        var kalintilar = EkipzenDerlemeleri.Hepsi
            .SelectMany(derleme => derleme.GetTypes())
            .Select(tip => tip.FullName ?? tip.Name)
            .Where(ad => KapsamDisiAdlar.Any(yasak => ad.Contains(yasak, StringComparison.OrdinalIgnoreCase)))
            .Order()
            .ToList();

        kalintilar.Should().BeEmpty("kapsam dışı modüller yeni projeye taşınmaz");
    }
}
