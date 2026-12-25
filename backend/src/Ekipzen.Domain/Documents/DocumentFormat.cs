namespace Ekipzen.Domain.Documents;

/// <summary>Arşive alınan dosya biçimi. Kişinin tarayıcısının bildirdiği tür kullanılmaz, buradan türetilir.</summary>
/// <param name="SignatureWithin">İmzanın bitmesi gereken bayt. Verilmezse dosya imzayla başlamalıdır.</param>
public sealed record DocumentFormat(
    string ContentType, IReadOnlyList<string> Extensions, byte[] Signature, int? SignatureWithin = null)
{
    /// <summary>
    /// Bazı programlar PDF'in başına boş satır ya da görünmez bir işaret koyar. Okuyucular imzayı ilk 1024 baytta arar.
    /// </summary>
    private const int PdfHeaderBytes = 1024;

    public static IReadOnlyList<DocumentFormat> All { get; } =
    [
        new("application/pdf", [".pdf"], "%PDF-"u8.ToArray(), PdfHeaderBytes),
        new("image/jpeg", [".jpg", ".jpeg"], [0xFF, 0xD8, 0xFF]),
        new("image/png", [".png"], [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        new("application/vnd.openxmlformats-officedocument.wordprocessingml.document", [".docx"], [0x50, 0x4B, 0x03, 0x04]),
    ];

    /// <summary>Adın uzantısına göre biçim; alınmayan uzantıda <c>null</c>.</summary>
    public static DocumentFormat? Of(string? fileName) =>
        All.FirstOrDefault(f => f.Extensions.Contains(Path.GetExtension(fileName), StringComparer.OrdinalIgnoreCase));

    /// <summary>Uzantısı değiştirilmiş dosya, içeriğinin başından anlaşılır.</summary>
    public bool Matches(ReadOnlySpan<byte> content) => 
        content[..Math.Min(content.Length, SignatureWithin ?? Signature.Length)].IndexOf(Signature) >= 0;
}
