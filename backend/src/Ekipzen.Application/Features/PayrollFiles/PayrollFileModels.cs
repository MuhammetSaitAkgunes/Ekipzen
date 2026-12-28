using Ekipzen.Application.Common;
using Ekipzen.Domain.PayrollFiles;
using Ekipzen.Domain.Platform;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Application.Features.PayrollFiles;

/// <summary>Üretilen dosya. Hiçbir yerde saklanmaz, istekle birlikte biter.</summary>
public sealed record PayrollFile(byte[] Content, string FileName, string ContentType)
{
    public override string ToString() => nameof(PayrollFile);
}

public sealed record PayrollFileFormatDto(string Code, string Name);

/// <summary>Dosyaya girecek satır: kişi ve çalışma döneminin ilk günü.</summary>
public sealed record EmploymentKey(int EmployeeId, DateOnly HireDate);

/// <summary>Dosyaya girebilecek bir kişi ve eksikleri. Değerlerin kendisi (TC, ücret, neden) burada yoktur.</summary>
/// <param name="StartsInMonth">Bu ay işe girdi; dosyada kendiliğinden seçilir.</param>
/// <param name="Missing">Biçimin zorunlu tuttuğu boş alanlar; doluysa kişi seçilemez.</param>
/// <param name="Notes">Programda elle bakılması gerekenler.</param>
public sealed record EmployeeFilePersonDto(
    int EmployeeId, string FirstName, string LastName, DateOnly HireDate, DateOnly? TerminationDate, bool StartsInMonth,
    IReadOnlyList<string> Missing, IReadOnlyList<string> Notes)
{
    public override string ToString() => $"{nameof(EmployeeFilePersonDto)} {EmployeeId}";
}

/// <summary>Bir dosyanın bir kez indirilmesi.</summary>
/// <param name="Format">Dosya biçiminin adı; biçim kalkmışsa kodu.</param>
public sealed record PayrollFileDownloadDto(
    int Id, DateTime DownloadedAtUtc, AccessRole Role, string Name, string Email, PayrollFileKind Kind, string Format, DateOnly Month,
    int RowCount)
{
    public override string ToString() => $"{nameof(PayrollFileDownloadDto)} {Id}";
}

public interface IPayrollFileReader
{
    /// <summary>O ay en az bir gün çalışanların o aydaki dönemleri, ada göre. Ücret ve durum o ayın kayıtlarıdır.</summary>
    Task<IReadOnlyList<EmployeeFileRow>> EmployeesOfAsync(TimesheetMonth month, CancellationToken cancellationToken);
}

/// <summary>Kimin hangi ayın dosyasını ne zaman indirdiği. Kayıt değişmez ve silinmez.</summary>
public interface IPayrollFileLog
{
    /// <summary>Dosya kişiye verilmeden hemen önce yazılır; yazılamazsa dosya verilmez.</summary>
    Task RecordAsync(
        PayrollFileKind kind, IPayrollFileFormat format, TimesheetMonth month, int rowCount, CancellationToken cancellationToken);

    /// <summary>En yenisi önce.</summary>
    Task<PagedResult<PayrollFileDownloadDto>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);
}
