namespace Ekipzen.Infrastructure.Documents;

/// <summary>Belge dosyalarının kök klasörü; web klasörünün dışındadır.</summary>
/// <param name="Path">Tam yol.</param>
public sealed record DocumentStorageFolder(string Path);
