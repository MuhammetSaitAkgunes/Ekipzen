using Ekipzen.Application.Common.Exceptions;

namespace Ekipzen.Application.Features.Documents;

/// <summary>Adresteki firmanın özlük belgeleri. Şifreleme ve dosyanın diskteki yeri bunun arkasında kalır.</summary>
public interface IEmployeeDocumentStore
{
    /// <summary>Geri çekilenler de, okunamayanlar da gelir; en yeni belge başta.</summary>
    /// <exception cref="NotFoundException">Bu firmada böyle bir personel yok.</exception>
    Task<IReadOnlyList<EmployeeDocumentDto>> ListAsync(int employeeId, CancellationToken cancellationToken);

    /// <summary>Aynı gönderim aynı içerikle yinelenirse ikinci bir belge açılmaz, ilki döner.</summary>
    /// <exception cref="NotFoundException">Bu firmada böyle bir personel yok.</exception>
    /// <exception cref="ConflictException">Aynı gönderim başka bir içerikle zaten kaydedilmiş.</exception>
    Task<EmployeeDocumentDto> AddAsync(UploadDocumentCommand upload, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">Bu personelin böyle bir belgesi yok ya da geri çekilmiş.</exception>
    /// <exception cref="ConflictException">Belgenin bilgisi bu arada değişmiş.</exception>
    Task<EmployeeDocumentDto> UpdateAsync(UpdateDocumentCommand update, CancellationToken cancellationToken);

    /// <summary>Zaten geri çekilmiş belge olduğu gibi döner; ilk neden korunur.</summary>
    /// <exception cref="NotFoundException">Bu personelin böyle bir belgesi yok.</exception>
    Task<EmployeeDocumentDto> WithdrawAsync(WithdrawDocumentCommand withdrawal, CancellationToken cancellationToken);

    /// <exception cref="NotFoundException">
    /// Bu personelin böyle bir belgesi yok, geri çekilmiş ya da dosyası sunucuda bulunamadı.
    /// </exception>
    Task<DocumentFile> OpenAsync(int employeeId, int documentId, CancellationToken cancellationToken);
}

/// <param name="Version">Düzeltirken geri gönderilir.</param>
/// <param name="Withdrawal">Doluysa belge geri çekilmiştir ve açılamaz.</param>
/// <param name="Unreadable">
/// Kaydın şifresi çözülemedi. Türü ve son tarihi doğrudur, metinleri boştur; dosyası büyük olasılıkla açılmaz.
/// </param>
public sealed record EmployeeDocumentDto(
    int Id,
    byte[] Version,
    DocumentDetails Document,
    string FileName,
    int SizeBytes,
    DateTime UploadedAtUtc,
    DocumentWithdrawal? Withdrawal,
    bool Unreadable = false)
{
    public override string ToString() => $"{nameof(EmployeeDocumentDto)} {Id}";
}

public sealed record DocumentWithdrawal(DateTime AtUtc, string Reason)
{
    public override string ToString() => nameof(DocumentWithdrawal);
}

/// <param name="ContentType">Betik sayılmayan, uzantıdan türetilmiş sabit tür.</param>
public sealed record DocumentFile(byte[] Content, string FileName, string ContentType)
{
    public override string ToString() => nameof(DocumentFile);
}
