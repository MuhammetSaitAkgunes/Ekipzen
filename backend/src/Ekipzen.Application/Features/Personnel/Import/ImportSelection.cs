using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>Kişinin seçtikleri. Dosya sunucuda tutulmaz, her adımda yeniden gelir.</summary>
/// <param name="Columns">Sütun (sıfırdan başlar) ve karşılığı. Yazılmayan sütun aktarılmaz.</param>
public sealed record ImportSelection(
    byte[] Content, string Sheet, int HeaderRow, IReadOnlyDictionary<int, ImportField> Columns)
{
    public ImportChoices Choices { get; init; } = new();

    /// <summary>
    /// Satırların gönderim numaraları. Dosya, eşleme ya da kişinin seçimi değişirse numaralar da değişir: başka bir içerik,
    /// önceki aktarımla eklenmiş sayılmaz.
    /// </summary>
    public Func<int, Guid> RowIds(Guid requestId)
    {
        var choices = JsonSerializer.SerializeToUtf8Bytes(new
        {
            requestId, Sheet, HeaderRow, columns = Columns.OrderBy(c => c.Key).Select(c => $"{c.Key}={c.Value}"),
            surnames = Choices.SurnameWords.OrderBy(c => c.Key).Select(c => $"{c.Key}={c.Value}"),
            Choices.WageFrom, Choices.WorkType, Choices.Status,
        });
        var key = SHA256.HashData([.. SHA256.HashData(Content), .. SHA256.HashData(choices)]);

        return row =>
        {
            Span<byte> number = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(number, row);
            return new Guid(HMACSHA256.HashData(key, number).AsSpan(0, 16));
        };
    }
}

public static class ImportLimits
{
    public const int FileMegabytes = 5;
    public const int FileBytes = FileMegabytes * 1024 * 1024;

    /// <summary>Tek aktarımdaki personel. Pilottaki firmaların kat kat üstünde.</summary>
    public const int Rows = 2000;

    /// <summary>Başlık bu kadar satırın içinde aranır; üstünde firma adı ve tarih olabilir.</summary>
    public const int HeaderSearch = 20;
}

public static class ImportFileRules
{
    public const string FileField = "File";

    public static IRuleBuilderOptions<T, byte[]> MustBeImportable<T>(this IRuleBuilder<T, byte[]> content) => content
        .Must(bytes => bytes is { Length: > 0 }).WithMessage("Dosya boş ya da gönderilmedi.").OverridePropertyName(FileField)
        .Must(bytes => bytes is not { Length: > ImportLimits.FileBytes })
        .WithMessage($"Dosya en çok {ImportLimits.FileMegabytes} MB olabilir.").OverridePropertyName(FileField);

    public static ValidationException Rejected(string message) =>
        new([new FluentValidation.Results.ValidationFailure(FileField, message)]);
}

public sealed class ImportSelectionValidator : AbstractValidator<ImportSelection>
{
    public ImportSelectionValidator(IValidator<ImportChoices> choices)
    {
        RuleFor(x => x.Content).MustBeImportable();
        RuleFor(x => x.Sheet).NotEmpty();
        RuleFor(x => x.HeaderRow).GreaterThan(0);
        RuleFor(x => x.Columns)
            .NotEmpty().WithMessage("En az bir sütun eşlenmeli.")
            .Must(columns => columns.Keys.All(column => column >= 0)).WithMessage("Sütun numarası geçersiz.")
            .Must(columns => columns.Values.Distinct().Count() == columns.Count)
            .WithMessage("Bir alan yalnız bir sütunla eşlenebilir.")
            .Must(columns => !columns.Values.Contains(ImportField.FullName)
                || !columns.Values.Any(field => field is ImportField.FirstName or ImportField.LastName))
            .WithMessage("Ad ile soyad ya tek sütundan ya da iki ayrı sütundan alınabilir, ikisi birden seçilemez.");
        RuleFor(x => x.Choices).NotNull().SetValidator(choices);
    }
}
