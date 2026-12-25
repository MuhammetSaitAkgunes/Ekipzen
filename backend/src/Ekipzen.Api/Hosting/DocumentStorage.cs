using Ekipzen.Infrastructure.Documents;

namespace Ekipzen.Api.Hosting;

/// <summary>Özlük belgelerinin klasörü. Web klasörünün dışındadır; dosyalara yalnız uçlardan ulaşılır.</summary>
public static class DocumentStorage
{
    public const string SettingName = "Documents:Path";

    public static void AddDocumentStorage(this WebApplicationBuilder builder)
    {
        var folder = Path.GetFullPath(Path.Combine(
            builder.Environment.ContentRootPath,
            builder.Configuration[SettingName]
            ?? throw new InvalidOperationException($"{SettingName} tanımlı değil.")));

        // Klasör yanlış yazılmışsa sessizce boş bir klasör açmak bütün belgeleri kaybolmuş gösterir.
        if (!builder.Environment.IsDevelopment() && !Directory.Exists(folder))
        {
            throw new InvalidOperationException($"{SettingName} klasörü yok; kısıtlı izinlerle önceden açın.");
        }

        builder.Services.AddSingleton(new DocumentStorageFolder(folder));
    }
}
