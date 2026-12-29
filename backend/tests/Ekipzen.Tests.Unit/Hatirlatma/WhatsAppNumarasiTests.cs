using Ekipzen.Domain.Reminders;
using FluentAssertions;

namespace Ekipzen.Tests.Unit.Hatirlatma;

/// <summary>Numaralar uydurmadır.</summary>
public sealed class WhatsAppNumarasiTests
{
    [Theory]
    [InlineData("0532 000 00 01", "905320000001")]
    [InlineData("532-000-00-01", "905320000001")]
    [InlineData("+90 (532) 000.00.01", "905320000001")]
    [InlineData("905320000001", "905320000001")]
    [InlineData("0090 532 000 00 01", "905320000001")]
    [InlineData("0212 000 00 01", "902120000001")]
    [InlineData("+49 151 0000001", "491510000001")]
    [InlineData("0049 151 0000001", "491510000001")]
    public void HerYazilis_BaglantiBicimineCevrilir(string yazilan, string beklenen) =>
        WhatsAppNumber.Normalize(yazilan).Should().Be(beklenen);

    /// <summary>Yanlış okunan numara, çalışan adlarını yabancı birine gönderirdi.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("0532 000 00")]
    [InlineData("0532 000 00 011")]
    [InlineData("49 151 0000001")]
    [InlineData("+90 532 000 00")]
    [InlineData("+90 0532 000 00 01")]
    [InlineData("0932 000 00 01")]
    [InlineData("+0532 000 00 01")]
    [InlineData("+1234567")]
    [InlineData("+1234567890123456")]
    [InlineData("0532 OOO OO O1")]
    [InlineData("٠٥٣٢٠٠٠٠٠٠١")]
    [InlineData("0532 000 00 01 / 0533 000 00 01")]
    [InlineData("+")]
    public void EminOlunamayanNumara_Reddedilir(string? yazilan) => WhatsAppNumber.Normalize(yazilan).Should().BeNull();
}
