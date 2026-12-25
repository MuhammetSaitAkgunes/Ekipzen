using Ekipzen.Application.Common;
using Ekipzen.Domain.Personnel;
using FluentValidation;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>Bir alanın sorunu. Metin hücredeki değeri yinelemez.</summary>
public sealed record ImportIssue(ImportField Field, string Message);

/// <summary>Karta çevrilmiş satır. Sorunu olan satır kaydedilmez.</summary>
public sealed record ParsedRow(int Number, EmployeeCard Card, IReadOnlyList<ImportIssue> Issues, bool IsHidden = false)
{
    public override string ToString() => nameof(ParsedRow);
}

/// <summary>Eşlenmiş sütunlardan kartı kurar ve kartın kendi kurallarıyla denetler.</summary>
/// <param name="columns">Alanın dosyadaki sütunu, sıfırdan başlar.</param>
/// <param name="rules">Formun da uyduğu kurallar; aktarımın ayrı bir kuralı yoktur.</param>
public sealed class EmployeeRowParser(IReadOnlyDictionary<ImportField, int> columns, IValidator<EmployeeCard> rules)
{
    private static readonly Dictionary<string, EducationLevel> EducationLevels = Choices(
        (EducationLevel.NotLiterate, ["Okur yazar değil", "Okuma yazma bilmiyor"]),
        (EducationLevel.PrimarySchool, ["İlkokul", "İlk"]),
        (EducationLevel.MiddleSchool, ["Ortaokul", "Orta", "İlköğretim", "İlköğretim okulu", "İÖO", "Ortaokul ya da İÖO", "Ortaokul veya İÖO"]),
        (EducationLevel.HighSchool, ["Lise", "Ortaöğretim", "Lise ve dengi", "Lise ve dengi okul", "Lise veya dengi okul", "Düz lise", "Genel lise",
            "Anadolu lisesi", "Fen lisesi", "Meslek lisesi", "Teknik lise", "Endüstri meslek lisesi", "EML", "Ticaret lisesi",
            "Ticaret meslek lisesi", "Kız meslek lisesi", "Sağlık meslek lisesi", "Mesleki ve teknik anadolu lisesi", "İmam hatip lisesi",
            "Açık lise", "Açıköğretim lisesi"]),
        (EducationLevel.University, ["Üniversite", "Yüksekokul", "Yüksekokul ya da üniversite", "Yüksekokul veya fakülte", "Lisans", "Ön lisans",
            "Fakülte", "Meslek yüksekokulu", "MYO", "Açıköğretim fakültesi", "AÖF"]),
        (EducationLevel.Masters, ["Yüksek lisans", "Y. lisans", "Master"]),
        (EducationLevel.Doctorate, ["Doktora"]));

    private static readonly Dictionary<string, ContractType> ContractTypes = Choices(
        (ContractType.Indefinite, ["Belirsiz süreli", "Belirsiz", "Süresiz", "Belirsiz süreli sözleşme", "Belirsiz süreli iş sözleşmesi"]),
        (ContractType.FixedTerm, ["Belirli süreli", "Belirli", "Süreli", "Belirli süreli sözleşme", "Belirli süreli iş sözleşmesi"]));

    private static readonly Dictionary<string, WorkType> WorkTypes = Choices(
        (WorkType.FullTime, ["Tam zamanlı", "Tam süreli", "Tam zaman", "Tam gün", "Tam", "Full time"]),
        (WorkType.PartTime, ["Kısmi zamanlı", "Kısmi süreli", "Yarı zamanlı", "Yarım gün", "Kısmi", "Part time"]),
        (WorkType.Remote, ["Uzaktan", "Uzaktan çalışma", "Evden", "Evden çalışma", "Home office"]));

    /// <summary>Eşlenmiş sütunların hepsi boş; "sıra no" gibi aktarılmayan bir sütun dolu olabilir.</summary>
    public bool IsBlank(SheetRow row) => columns.Values.All(column => row[column].Kind == CellKind.Empty);

    public ParsedRow Parse(SheetRow row)
    {
        var issues = new List<ImportIssue>();
        var (firstName, lastName) = Names(row, issues);
        var card = new EmployeeCard
        {
            FirstName = firstName,
            LastName = lastName,
            NationalId = Take(ImportField.NationalId, CellReader.NationalId),
            BirthDate = Take(ImportField.BirthDate, CellReader.Date),
            EducationLevel = Take(ImportField.EducationLevel, cell => CellReader.Choice(
                cell, EducationLevels, "Okur yazar değil, İlkokul, Ortaokul, Lise, Üniversite, Yüksek lisans, Doktora")),
            Phone = Take(ImportField.Phone, CellReader.Phone),
            Email = Take(ImportField.Email, CellReader.Text),
            Address = Take(ImportField.Address, CellReader.Text),
            EmergencyContactName = Take(ImportField.EmergencyContactName, CellReader.Text),
            EmergencyContactPhone = Take(ImportField.EmergencyContactPhone, CellReader.Phone),
            HireDate = Take(ImportField.HireDate, CellReader.Date),
            TerminationDate = Take(ImportField.TerminationDate, CellReader.Date),
            JobTitle = Take(ImportField.JobTitle, CellReader.Text),
            Department = Take(ImportField.Department, CellReader.Text),
            OccupationCode = Take(ImportField.OccupationCode, CellReader.OccupationCode),
            ContractType = Take(ImportField.ContractType, cell => CellReader.Choice(
                cell, ContractTypes, "Belirsiz süreli, Belirli süreli")),
            WorkType = Take(ImportField.WorkType, cell => CellReader.Choice(
                cell, WorkTypes, "Tam zamanlı, Kısmi zamanlı, Uzaktan")),
            Iban = Take(ImportField.Iban, CellReader.Iban),
        };

        // Okunamayan hücre kartta boş durur; "yazılmalı" demek asıl nedeni gizlerdi.
        var unread = issues.Select(issue => issue.Field).ToHashSet();
        issues.AddRange(rules.Validate(card).Errors
            .Select(error => new ImportIssue(FieldOf(error.PropertyName), error.ErrorMessage))
            .Where(issue => !unread.Contains(issue.Field)));
        return new ParsedRow(row.Number, card, issues, row.IsHidden);

        T? Take<T>(ImportField field, Func<SheetCell, CellReading<T>> read) => this.Take(row, field, read, issues);
    }

    private (string? First, string? Last) Names(SheetRow row, List<ImportIssue> issues)
    {
        if (!columns.ContainsKey(ImportField.FullName))
        {
            return (Take(row, ImportField.FirstName, CellReader.Text, issues), Take(row, ImportField.LastName, CellReader.Text, issues));
        }

        var name = InputText.Clean(Take(row, ImportField.FullName, CellReader.Text, issues));
        var space = name?.LastIndexOf(' ') ?? -1;
        return space < 0 ? (name, null) : (name![..space], name[(space + 1)..]);
    }

    private T? Take<T>(SheetRow row, ImportField field, Func<SheetCell, CellReading<T>> read, List<ImportIssue> issues)
    {
        if (!columns.TryGetValue(field, out var column))
        {
            return default;
        }

        var (value, problem) = read(row[column]);
        if (problem is not null)
        {
            issues.Add(new ImportIssue(field, problem));
        }

        return value;
    }

    /// <summary>Ad ile soyad tek sütundan geldiyse ikisinin hatası da o sütunundur.</summary>
    private ImportField FieldOf(string property)
    {
        var field = Enum.Parse<ImportField>(property);
        return field is ImportField.FirstName or ImportField.LastName && columns.ContainsKey(ImportField.FullName)
            ? ImportField.FullName
            : field;
    }

    private static Dictionary<string, T> Choices<T>(params (T Value, string[] Texts)[] choices) =>
        choices.SelectMany(c => c.Texts.Select(text => (Key: TurkishText.Key(text), c.Value)))
            .ToDictionary(c => c.Key, c => c.Value);
}
