namespace Ekipzen.Domain.Common;

/// <summary>Resmî bir listedeki kod ve adı. Yayımlanan kod değişmez ve silinmez: kayıtlarda yalnız kod durur.</summary>
public sealed record NamedCode(string Code, string Name);
