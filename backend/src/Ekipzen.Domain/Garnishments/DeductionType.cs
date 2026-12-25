namespace Ekipzen.Domain.Garnishments;

/// <summary>Alacağın türü. Ücretten ne kadar ve hangi öncelikle kesileceği türe göre değişir.</summary>
public enum DeductionType
{
    /// <summary>Sıradan icra takibi.</summary>
    Enforcement,

    Alimony,

    /// <summary>Vergi dairesi ya da SGK gibi bir kamu alacaklısı.</summary>
    PublicDebt,
}
