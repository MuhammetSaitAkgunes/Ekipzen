using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Personnel;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Application.Features.PayrollFiles;

/// <summary>
/// Bir bordro programının ya da genel Excel'in dosyalarını yazar. Yeni bir program yeni bir sınıftır: adı, kodları ve
/// yazımları yalnız onun içindedir, çekirdek hiçbirini tanımaz.
/// </summary>
public interface IPayrollFileFormat
{
    /// <summary>Kayıtlarda duran, değişmeyen kod.</summary>
    string Code { get; }

    /// <summary>Kişinin seçerken gördüğü ad.</summary>
    string Name { get; }

    /// <summary>Uzantısı ve içerik türü.</summary>
    SpreadsheetKind Kind { get; }

    FileRowCheck Check(EmployeeFileRow row);

    byte[] Write(EmployeeFileData data);

    FileRowCheck Check(TimesheetFileRow row);

    byte[] Write(TimesheetFileData data);
}

public enum SpreadsheetKind
{
    Xls,
    Xlsx,
}

/// <summary>Satırın dosyaya yazılmadan önceki denetimi. Metinler değer taşımaz, yalnız alanı söyler.</summary>
/// <param name="Missing">Biçimin zorunlu tuttuğu boş alanlar; biri bile varsa kişi dosyaya giremez.</param>
/// <param name="Notes">Dosyaya sığmayan ya da programda elle bakılması gerekenler.</param>
public sealed record FileRowCheck(IReadOnlyList<string> Missing, IReadOnlyList<string> Notes);

/// <summary>Bir personelin bir çalışma dönemi; aynı ay çıkıp yeniden giren kişi iki satırdır.</summary>
public interface IPayrollFileRow
{
    int EmployeeId { get; }

    EmployeeCard Card { get; }
}

public sealed record EmployeeFileRow : IPayrollFileRow
{
    public required int EmployeeId { get; init; }

    /// <summary>Kişinin kartı; iş bilgileri ve tarihleri bu dönemindir.</summary>
    public required EmployeeCard Card { get; init; }

    /// <summary>O ay geçerli ücret; yazılmamışsa ya da okunamıyorsa boş.</summary>
    public WageTerms? Wage { get; init; }

    /// <summary>O ay geçerli sigorta ve vergi durumu; yazılmamışsa ya da okunamıyorsa boş.</summary>
    public PayrollStatusValues? Status { get; init; }

    public override string ToString() => $"{nameof(EmployeeFileRow)} {EmployeeId}";
}

public sealed record EmployeeFileData(string CompanyName, TimesheetMonth Month, IReadOnlyList<EmployeeFileRow> Rows)
{
    public override string ToString() => nameof(EmployeeFileData);
}

/// <summary>Bir çalışma döneminin kapanmış aydaki puantajı.</summary>
public sealed record TimesheetFileRow : IPayrollFileRow
{
    public required int EmployeeId { get; init; }

    /// <summary>Ad, soyad, TC kimlik numarası, dönemin tarihleri ve ayrılış nedeni.</summary>
    public required EmployeeCard Card { get; init; }

    /// <summary>Ayın her günü; dönemin dışında kalanlar <see cref="TimesheetDayKind.OutsideEmployment"/>.</summary>
    public required IReadOnlyList<TimesheetDay> Days { get; init; }

    /// <summary>Kapanışta güvenle bulunamayan sayı boştur; dosyaya da boş yazılır, yerine sayı konmaz.</summary>
    public required TimesheetTotals Totals { get; init; }

    /// <summary>Fazla çalışma, tatil çalışması ve yemek: firmanın uyguladığı oranla.</summary>
    public required IReadOnlyList<PayLine> ExtraPay { get; init; }

    public WageTerms? Wage { get; init; }

    public PayrollStatusValues? Status { get; init; }

    public override string ToString() => $"{nameof(TimesheetFileRow)} {EmployeeId}";
}

public sealed record TimesheetFileData(string CompanyName, TimesheetMonth Month, IReadOnlyList<TimesheetFileRow> Rows)
{
    public override string ToString() => nameof(TimesheetFileData);
}
