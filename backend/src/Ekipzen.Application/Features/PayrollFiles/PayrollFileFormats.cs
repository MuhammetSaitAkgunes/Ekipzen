using Ekipzen.Application.Common;
using Ekipzen.Domain.Timesheets;
using FluentValidation;

namespace Ekipzen.Application.Features.PayrollFiles;

/// <summary>Uygulamadaki dosya biçimleri. Yeni biçim yalnız kendi sınıfıyla eklenir, buraya yazılmaz.</summary>
public sealed class PayrollFileFormats(IEnumerable<IPayrollFileFormat> formats)
{
    private readonly Dictionary<string, IPayrollFileFormat> _formats = formats.ToDictionary(format => format.Code, StringComparer.Ordinal);

    public IReadOnlyList<PayrollFileFormatDto> All { get; } =
        [.. formats.OrderBy(format => format.Name, StringComparer.Create(TurkishText.Culture, ignoreCase: true))
            .Select(format => new PayrollFileFormatDto(format.Code, format.Name))];

    public string NameOf(string code) => _formats.TryGetValue(code, out var format) ? format.Name : code;

    /// <exception cref="ValidationException">Böyle bir biçim yok.</exception>
    public IPayrollFileFormat Get(string? code) =>
        code is not null && _formats.TryGetValue(code, out var format)
            ? format
            : throw new ValidationException([new("Format", "Dosya biçimi listeden seçilmeli.")]);

    /// <summary>"defne-tekstil-personel-2026-12.xls": birden çok firmanın dosyaları karışmasın.</summary>
    internal static PayrollFile Name(IPayrollFileFormat format, string company, string subject, TimesheetMonth month, byte[] content)
    {
        var (extension, contentType) = format.Kind switch
        {
            SpreadsheetKind.Xls => ("xls", "application/vnd.ms-excel"),
            _ => ("xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
        };
        return new PayrollFile(
            content, $"{string.Join('-', [.. TurkishText.Words(company), subject])}-{month.First:yyyy-MM}.{extension}", contentType);
    }
}
