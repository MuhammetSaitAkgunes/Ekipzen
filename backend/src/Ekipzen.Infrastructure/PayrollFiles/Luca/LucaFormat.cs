using Ekipzen.Application.Features.PayrollFiles;
using Ekipzen.Infrastructure.Spreadsheets;

namespace Ekipzen.Infrastructure.PayrollFiles.Luca;

/// <summary>Luca'nın iki yükleme şablonu: "Personel Excel Aktarma" ve ek kazançlı puantaj dosyası.</summary>
/// <remarks>
/// Şablonlar 28.12.2026'da Luca'dan indirildi; ikisi de .xls'tir. Luca .xlsx kabul ediyor mu bilinmediği için aynı biçim
/// yazılır.
/// </remarks>
public sealed class LucaFormat : IPayrollFileFormat
{
    public string Code => "luca";

    public string Name => "Luca";

    public SpreadsheetKind Kind => SpreadsheetKind.Xls;

    public FileRowCheck Check(EmployeeFileRow row) => LucaEmployeeSheet.Check(row);

    public byte[] Write(EmployeeFileData data) => XlsWriter.Write(LucaEmployeeSheet.Build(data));

    public FileRowCheck Check(TimesheetFileRow row) => LucaTimesheetSheet.Check(row);

    public byte[] Write(TimesheetFileData data) => XlsWriter.Write(LucaTimesheetSheet.Build(data));
}
