using System.Reflection;
using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Pay;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>Kayıtlı bilginin dosyayla tamamlanmış hali.</summary>
/// <param name="Filled">Boşken dolan alanlar.</param>
/// <param name="Differences">Dosyada başka türlü yazan alanlar; kayıtlı değer kalır.</param>
public sealed record Completion<T>(T Result, IReadOnlyList<ImportField> Filled, IReadOnlyList<ImportField> Differences)
{
    public override string ToString() => nameof(Completion<>);
}

/// <summary>Yeniden aktarılan kişinin yalnız boş alanları dolar, dolu alan hiç değişmez.</summary>
/// <remarks>Alanlar tek tek yazılmaz, tipin kendisinden okunur: karta eklenen yeni alan burada unutulamaz.</remarks>
public static class CardCompletion
{
    private static readonly PropertyInfo[] CardFields = typeof(EmployeeCard).GetProperties();

    private static readonly PropertyInfo[] StatusFields = typeof(PayrollStatusValues).GetProperties();

    /// <summary>
    /// Birlikte anlamlı alanlar. Biri dosyada farklıysa ya da ikisinin aynı şeyi anlattığı belli değilse ötekiler de alınmaz: bir
    /// bankanın adıyla başka bir bankanın hesabı yan yana gelirdi.
    /// </summary>
    private static readonly ImportField[][] Together =
    [
        [ImportField.Iban, ImportField.BankName, ImportField.BankBranch, ImportField.BankAccountNumber],
        [ImportField.TerminationDate, ImportField.TerminationReason],
        [ImportField.EmergencyContactName, ImportField.EmergencyContactPhone],
    ];

    /// <summary>Hesabın kendisini belirleyen alanlar; bankanın adı aynı olsa da hesap başka olabilir.</summary>
    private static readonly ImportField[] Accounts = [ImportField.Iban, ImportField.BankAccountNumber];

    public static Completion<EmployeeCard> Of(EmployeeCard saved, EmployeeCard file)
    {
        // Aynı ad başka yerinden bölünmüş olabilir; tek sütunlu dosya nereden bölüneceğini söylemez.
        if (PersonKey.NameOf(saved.FirstName!, saved.LastName!) == PersonKey.NameOf(file.FirstName!, file.LastName!))
        {
            file = file with { FirstName = saved.FirstName, LastName = saved.LastName };
        }

        var (filled, differences) = Compare(CardFields, saved, file);
        var withheld = Together.Where(group => group.Any(differences.Contains) || IsUnrelated(group, saved, file))
            .SelectMany(group => group.Where(filled.Contains)).ToList();
        filled = [.. filled.Except(withheld)];
        var result = saved with { };
        foreach (var field in CardFields.Where(field => filled.Contains(FieldOf(field))))
        {
            field.SetValue(result, field.GetValue(file));
        }

        return new(result, filled, [.. differences, .. withheld]);
    }

    /// <summary>Kayıtlı bilgi gruptan bir şey söylüyor, dosya ise onu doğrulamıyor. Hesap yazıyorsa doğrulanması gereken odur.</summary>
    private static bool IsUnrelated(ImportField[] group, EmployeeCard saved, EmployeeCard file)
    {
        var known = Written(saved).Where(group.Contains).ToList();
        var accounts = known.Where(Accounts.Contains).ToList();
        return known.Count > 0 && !Written(file).Intersect(accounts.Count > 0 ? accounts : known).Any();
    }

    /// <remarks>
    /// Dosyada sigorta durumu yazmıyorsa ötekiler olağan sigortalı için söylenmiştir. Kayıtlı durumu başka olana (emekli, stajyer)
    /// teşvik ve vergi bilgisi de uymaz.
    /// </remarks>
    public static Completion<PayrollStatusValues> Of(PayrollStatusValues saved, PayrollStatusValues file)
    {
        var (filled, differences) = Compare(StatusFields, saved, file);
        if (!file.FitsInsurance(saved.Insurance))
        {
            return new(saved, [], [.. differences, .. filled]);
        }

        var result = new PayrollStatusValues(
            saved.Insurance ?? file.Insurance, saved.Incentive ?? file.Incentive, saved.Disability ?? file.Disability,
            saved.AppliesMinimumWageExemption ?? file.AppliesMinimumWageExemption);
        return new(result, filled, differences);
    }

    /// <summary>Dolu alanlar; yeni kişide kaydedilecek olanlar bunlardır.</summary>
    public static IEnumerable<ImportField> Written(EmployeeCard card) => Written(CardFields, card);

    public static IEnumerable<ImportField> Written(PayrollStatusValues? status) => status is null ? [] : Written(StatusFields, status);

    private static IEnumerable<ImportField> Written(PropertyInfo[] fields, object values) =>
        fields.Where(field => field.GetValue(values) is not null).Select(FieldOf);

    private static (List<ImportField> Filled, List<ImportField> Differences) Compare(PropertyInfo[] fields, object saved, object file)
    {
        var pairs = fields.Select(field => (Field: FieldOf(field), Saved: field.GetValue(saved), File: field.GetValue(file)))
            .Where(pair => pair.File is not null).ToList();
        return (
            [.. pairs.Where(pair => pair.Saved is null).Select(pair => pair.Field)],
            [.. pairs.Where(pair => pair.Saved is not null && !AreSame(pair.Saved, pair.File!)).Select(pair => pair.Field)]);
    }

    private static bool AreSame(object saved, object file) => saved is string text
        ? TurkishText.Lower(text) == TurkishText.Lower((string)file)
        : saved.Equals(file);

    private static ImportField FieldOf(PropertyInfo field) => Enum.Parse<ImportField>(field.Name);
}
