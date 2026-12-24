namespace Ekipzen.Tests.Integration.Kimlik;

/// <summary>Kilit ve oturum süresini beklemeden denemek için ileri alınabilen saat.</summary>
public sealed class AyarliSaat : TimeProvider
{
    private TimeSpan _kayma = TimeSpan.Zero;

    public void IleriAl(TimeSpan sure) => _kayma += sure;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _kayma;
}
