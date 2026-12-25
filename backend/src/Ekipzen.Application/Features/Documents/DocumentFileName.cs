using System.Globalization;
using Ekipzen.Application.Common;

namespace Ekipzen.Application.Features.Documents;

/// <summary>Kişinin verdiği dosya adı. Yalnız gösterilir ve indirirken kullanılır; diskteki yol bundan kurulmaz.</summary>
internal static class DocumentFileName
{
    /// <remarks>
    /// Bazı tarayıcılar tam yolu gönderir. Görünmeyen karakterler uzantıyı başka gösterebildiği için atılır.
    /// </remarks>
    public static string Clean(string fileName)
    {
        var name = fileName[(fileName.LastIndexOfAny(['/', '\\']) + 1)..];
        return InputText.Clean(string.Concat(name.Where(IsVisible))) ?? string.Empty;
    }

    private static bool IsVisible(char character) =>
        char.GetUnicodeCategory(character) is not (UnicodeCategory.Control or UnicodeCategory.Format);
}
