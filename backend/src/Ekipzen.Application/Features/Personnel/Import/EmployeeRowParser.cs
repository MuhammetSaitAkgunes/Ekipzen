using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Application.Features.Personnel.Occupations;
using Ekipzen.Domain.Common;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Statutory;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using FluentValidation;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>Bir alanın sorunu ya da uyarısı. Metin hücredeki kişisel değeri yinelemez.</summary>
public sealed record ImportIssue(ImportField Field, string Message);

/// <summary>Karta çevrilmiş satır. Sorunu olan satır kaydedilmez.</summary>
/// <param name="Number">Excel'deki satır numarası.</param>
/// <param name="Card">Personelin kartı.</param>
/// <param name="Issues">Satırın sorunları.</param>
/// <param name="IsHidden">Satır Excel'de gizli ya da süzülmüş.</param>
/// <param name="Status">Sigorta ve vergi durumu; ne dosyada ne kişinin seçiminde varsa boş.</param>
public sealed record ParsedRow(
    int Number, EmployeeCard Card, IReadOnlyList<ImportIssue> Issues, bool IsHidden = false, PayrollStatusValues? Status = null)
{
    /// <summary>Dosyadan ücret alınmıyorsa boş.</summary>
    public ImportWage? Wage { get; init; }

    /// <summary>Kodu okunan mesleğin resmî listedeki adı.</summary>
    public NamedCode? Occupation { get; init; }

    /// <summary>Satırın kaydedilmesini engellemeyen uyarılar.</summary>
    public IReadOnlyList<ImportIssue> Notices { get; init; } = [];

    public override string ToString() => nameof(ParsedRow);
}

/// <summary>Eşlenmiş sütunlardan kartı kurar ve kartın kendi kurallarıyla denetler.</summary>
/// <param name="columns">Alanın dosyadaki sütunu, sıfırdan başlar.</param>
/// <param name="rules">Formun da uyduğu kurallar; aktarımın ayrı bir kuralı yoktur.</param>
/// <param name="occupations">Resmî meslek listesi.</param>
/// <param name="choices">Kişinin dosyaya ekledikleri.</param>
public sealed class EmployeeRowParser(
    IReadOnlyDictionary<ImportField, int> columns, IValidator<EmployeeCard> rules, OccupationList occupations, ImportChoices choices)
{
    private readonly WageReader _wages = new(columns, choices.WageFrom, StatutoryCalendar.Official);

    private static readonly Dictionary<string, Gender> Genders = CellReader.Choices(
        (Gender.Female, ["Kadın", "K", "Bayan"]),
        (Gender.Male, ["Erkek", "E", "Bay"]));

    private static readonly Dictionary<string, EducationLevel> EducationLevels = CellReader.Choices(
        (EducationLevel.NotLiterate, ["Okur yazar değil", "Okuma yazma bilmiyor"]),
        (EducationLevel.PrimarySchool, ["İlkokul", "İlk"]),
        (EducationLevel.MiddleSchool, ["Ortaokul", "Orta", "İlköğretim", "İlköğretim okulu", "İÖO", "Ortaokul ya da İÖO", "Ortaokul veya İÖO"]),
        (EducationLevel.HighSchool, ["Lise", "Ortaöğretim", "Lise ve dengi", "Lise ve dengi okul", "Lise veya dengi okul", "Düz lise", "Genel lise",
            "Anadolu lisesi", "Fen lisesi", "Meslek lisesi", "Teknik lise", "Endüstri meslek lisesi", "EML", "Ticaret lisesi",
            "Ticaret meslek lisesi", "Kız meslek lisesi", "Sağlık meslek lisesi", "Mesleki ve teknik anadolu lisesi", "İmam hatip lisesi",
            "Açık lise", "Açıköğretim lisesi"]),
        (EducationLevel.HigherEducation, ["Yüksekokul ya da üniversite", "Yüksekokul veya üniversite", "Yüksekokul veya fakülte",
            "Yüksekokul ya da üniversite (hangisi belirtilmemiş)", "Açıköğretim fakültesi", "AÖF"]),
        (EducationLevel.College, ["Yüksekokul", "Ön lisans", "Meslek yüksekokulu", "MYO"]),
        (EducationLevel.University, ["Üniversite", "Lisans", "Fakülte"]),
        (EducationLevel.Masters, ["Yüksek lisans", "Y. lisans", "Master"]),
        (EducationLevel.Doctorate, ["Doktora"]));

    private static readonly Dictionary<string, ContractType> ContractTypes = CellReader.Choices(
        (ContractType.Indefinite, ["Belirsiz süreli", "Belirsiz", "Süresiz", "Belirsiz süreli sözleşme", "Belirsiz süreli iş sözleşmesi"]),
        (ContractType.FixedTerm, ["Belirli süreli", "Belirli", "Süreli", "Belirli süreli sözleşme", "Belirli süreli iş sözleşmesi"]));

    private static readonly Dictionary<string, WorkType> WorkTypes = CellReader.Choices(
        (WorkType.FullTime, ["Tam zamanlı", "Tam süreli", "Tam zaman", "Tam gün", "Tam", "Full time"]),
        (WorkType.PartTime, ["Kısmi zamanlı", "Kısmi süreli", "Yarı zamanlı", "Yarım gün", "Kısmi", "Part time"]),
        (WorkType.Remote, ["Uzaktan", "Uzaktan çalışma", "Evden", "Evden çalışma", "Home office"]));

    private static readonly Dictionary<string, InsuranceStatus> InsuranceStatuses = CellReader.Choices(
        (InsuranceStatus.FullCoverage, ["Tüm sigorta kolları", "Tüm sigorta kollarına tabi", "Normal", "4a"]),
        (InsuranceStatus.SupportPremium, ["Emekli", "Sosyal güvenlik destek primi", "SGDP", "Emekli SGDP"]),
        (InsuranceStatus.ApprenticeOrIntern, ["Çırak", "Stajyer", "Çırak ya da stajyer"]),
        (InsuranceStatus.Other, ["Diğer"]));

    private static readonly Dictionary<string, DisabilityDegree> DisabilityDegrees = CellReader.Choices(
        (DisabilityDegree.None, ["Yok", "Hayır", "Engelli değil"]),
        (DisabilityDegree.First, ["1", "1. derece", "Birinci derece"]),
        (DisabilityDegree.Second, ["2", "2. derece", "İkinci derece"]),
        (DisabilityDegree.Third, ["3", "3. derece", "Üçüncü derece"]));

    private static readonly Dictionary<string, bool> Answers = CellReader.Choices((true, ["Evet", "E", "Var"]), (false, ["Hayır", "H", "Yok"]));

    private static readonly ImportField[] BankFields = [ImportField.Iban, ImportField.BankName, ImportField.BankBranch, ImportField.BankAccountNumber];

    private static readonly HashSet<string> NoIncentive = [.. new[] { "Yok", "Teşvik yok", "Teşviksiz" }.Select(TurkishText.Key)];

    /// <summary>Eşlenmiş sütunların hepsi boş; "sıra no" gibi aktarılmayan bir sütun dolu olabilir.</summary>
    public bool IsBlank(SheetRow row) => columns.Values.All(column => row[column].Kind == CellKind.Empty);

    public ParsedRow Parse(SheetRow row)
    {
        var issues = new List<ImportIssue>();
        var (firstName, lastName) = Names(row, issues);
        var occupation = columns.TryGetValue(ImportField.OccupationCode, out var column) ? OccupationReader.Read(row[column], occupations) : default;
        var (iban, account) = BankAccount(row, issues);
        var card = new EmployeeCard
        {
            FirstName = firstName,
            LastName = lastName,
            NationalId = Take(ImportField.NationalId, CellReader.NationalId),
            BirthDate = Take(ImportField.BirthDate, CellReader.Date),
            Gender = Take(ImportField.Gender, cell => CellReader.Choice(cell, Genders, "Kadın, Erkek")),
            EducationLevel = Take(ImportField.EducationLevel, cell => CellReader.Choice(
                cell, EducationLevels, "Okur yazar değil, İlkokul, Ortaokul, Lise, Yüksekokul, Üniversite, Yüksek lisans, Doktora")),
            Phone = Take(ImportField.Phone, CellReader.Phone),
            Email = Take(ImportField.Email, CellReader.Text),
            Address = Take(ImportField.Address, CellReader.Text),
            EmergencyContactName = Take(ImportField.EmergencyContactName, CellReader.Text),
            EmergencyContactPhone = Take(ImportField.EmergencyContactPhone, CellReader.Phone),
            HireDate = Take(ImportField.HireDate, CellReader.Date),
            TerminationDate = Take(ImportField.TerminationDate, CellReader.Date),
            TerminationReason = Take(ImportField.TerminationReason, cell => CellReader.Code(
                cell, TerminationReasons.All, "Yalnız SGK'nın ayrılış nedeni kodu yazılmalı, ör. 03.")),
            JobTitle = Take(ImportField.JobTitle, CellReader.Text),
            Department = Take(ImportField.Department, CellReader.Text),
            OccupationCode = occupation.Occupation?.Code,
            ContractType = Take(ImportField.ContractType, cell => CellReader.Choice(
                cell, ContractTypes, "Belirsiz süreli, Belirli süreli")),
            WorkType = Take(ImportField.WorkType, cell => CellReader.Choice(
                cell, WorkTypes, "Tam zamanlı, Kısmi zamanlı, Uzaktan")) ?? choices.WorkType,
            Iban = iban,
            BankName = Take(ImportField.BankName, CellReader.Text),
            BankBranch = Take(ImportField.BankBranch, CellReader.Number),
            BankAccountNumber = account,
            InsuranceNumber = Take(ImportField.InsuranceNumber, CellReader.Number),
        };

        var status = Status(row, issues);

        // Okunamayan hücre kartta boş durur; "yazılmalı" demek asıl nedeni gizlerdi.
        var unread = issues.Select(issue => issue.Field).ToHashSet();
        issues.AddRange(rules.Validate(card).Errors
            .Select(error => new ImportIssue(FieldOf(error.PropertyName), error.ErrorMessage))
            .Where(issue => !unread.Contains(issue.Field)));
        var optional = issues.FindAll(issue => BankFields.Contains(issue.Field) || issue.Field == ImportField.InsuranceNumber);
        card = WithoutUnreadable(card, optional);
        return new ParsedRow(row.Number, card, [.. issues.Except(optional)], row.IsHidden, status.IsEmpty() ? null : status)
        {
            Wage = _wages.Read(row, card),
            Occupation = occupation.Occupation,
            Notices = [.. NoticeOf(occupation), .. optional.Select(LeftEmpty)],
        };

        T? Take<T>(ImportField field, Func<SheetCell, CellReading<T>> read) => this.Take(row, field, read, issues);
    }

    /// <summary>Satırın kendi durumu, kalanı herkes için seçilen.</summary>
    private PayrollStatusValues Status(SheetRow row, List<ImportIssue> issues)
    {
        var insurance = Take(ImportField.Insurance, cell => CellReader.Choice(
            cell, InsuranceStatuses, "Tüm sigorta kolları, Emekli, Çırak ya da stajyer, Diğer"));
        var bulk = choices.Status.FitsInsurance(insurance) ? choices.Status : new(null, null, null, null);
        return new PayrollStatusValues(
            insurance ?? bulk.Insurance,
            Take(ImportField.Incentive, Incentive) ?? bulk.Incentive,
            Take(ImportField.Disability, cell => CellReader.Choice(cell, DisabilityDegrees, "Yok, 1. derece, 2. derece, 3. derece"))
                ?? bulk.Disability,
            Take(ImportField.AppliesMinimumWageExemption, cell => CellReader.Choice(cell, Answers, "Evet, Hayır"))
                ?? bulk.AppliesMinimumWageExemption);

        T? Take<T>(ImportField field, Func<SheetCell, CellReading<T>> read) => this.Take(row, field, read, issues);
    }

    private static ImportIssue[] NoticeOf(OccupationReading occupation) =>
        occupation.Notice is { } notice ? [new ImportIssue(ImportField.OccupationCode, notice)] : [];

    private static ImportIssue LeftEmpty(ImportIssue issue) => issue with
    {
        Message = $"{issue.Message} {(BankFields.Contains(issue.Field) ? "Banka bilgilerinin hepsi boş bırakıldı." : "Boş bırakıldı.")}",
    };

    /// <summary>
    /// Kim olduğunu belirlemeyen numaralardaki sorun kişiyi durdurmaz. Banka bilgileri birlikte boşalır: hesabı okunamayan
    /// kişinin yalnız bankası yazılsaydı eksiği görünmezdi.
    /// </summary>
    private static EmployeeCard WithoutUnreadable(EmployeeCard card, List<ImportIssue> optional)
    {
        if (optional.Exists(issue => BankFields.Contains(issue.Field)))
        {
            card = card with { Iban = null, BankName = null, BankBranch = null, BankAccountNumber = null };
        }

        return optional.Exists(issue => issue.Field == ImportField.InsuranceNumber) ? card with { InsuranceNumber = null } : card;
    }

    private static CellReading<string> Incentive(SheetCell cell) =>
        cell.Kind == CellKind.Text && NoIncentive.Contains(TurkishText.Key(cell.Text!))
            ? new(InsuranceIncentives.None)
            : CellReader.Code(
                cell, InsuranceIncentives.All, "Tek bir teşvik kanun numarası yazılmalı, ör. 05510; yoksa Yok.", "sayılı Kanun", "sayılı");

    private (string? First, string? Last) Names(SheetRow row, List<ImportIssue> issues)
    {
        if (!columns.ContainsKey(ImportField.FullName))
        {
            return (Take(row, ImportField.FirstName, CellReader.Text, issues), Take(row, ImportField.LastName, CellReader.Text, issues));
        }

        var words = InputText.Clean(Take(row, ImportField.FullName, CellReader.Text, issues))?.Split(' ') ?? [];
        if (words.Length < 2)
        {
            return (words.FirstOrDefault(), null);
        }

        // Dosya bu arada değişmişse seçim başka bir adın olabilir; ad yine de boş kalmaz.
        var surname = Math.Min(choices.SurnameWords.GetValueOrDefault(row.Number, 1), words.Length - 1);
        return (string.Join(' ', words[..^surname]), string.Join(' ', words[^surname..]));
    }

    /// <summary>Hesap no sütunundaki geçerli IBAN kendi alanına gider; kalanı hesap numarasıdır.</summary>
    private (string? Iban, string? Account) BankAccount(SheetRow row, List<ImportIssue> issues)
    {
        var iban = Take(row, ImportField.Iban, CellReader.Iban, issues);
        var account = Take(row, ImportField.BankAccountNumber, CellReader.BankAccount, issues);
        if (!CellReader.IsIbanLike(account))
        {
            return (iban, account);
        }

        if (iban is not null && !string.Equals(InputText.Compact(iban), InputText.Compact(account), StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new ImportIssue(ImportField.BankAccountNumber, "IBAN sütununda başka bir IBAN var. Hangisi doğruysa onu bırakın."));
        }

        return (iban ?? account, null);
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
}
