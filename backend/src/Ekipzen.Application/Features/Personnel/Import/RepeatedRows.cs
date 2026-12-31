using Ekipzen.Application.Common;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>
/// Dosyada birden çok geçen kişi. Hangi satırın doğru olduğu bilinemez; biri sessizce seçilmez, dosyada
/// düzeltilmesi istenir.
/// </summary>
public static class RepeatedRows
{
    public static IReadOnlyList<ParsedRow> Mark(IReadOnlyList<ParsedRow> rows)
    {
        var byNationalId = rows.Where(row => row.Card.NationalId is not null).ToLookup(row => row.Card.NationalId);
        var byPerson = rows.ToLookup(row => PersonKey.Of(row.Card));

        return [.. rows.Select(row => IssueOf(row) is { } issue ? row with { Issues = [.. row.Issues, issue] } : row)];

        ImportIssue? IssueOf(ParsedRow row)
        {
            if (row.Card.NationalId is { } nationalId)
            {
                return Others(byNationalId[nationalId], row) is { } same
                    ? new ImportIssue(ImportField.NationalId, $"Aynı TC kimlik numarası {same}. satırda da var.")
                    : null;
            }

            return PersonKey.Of(row.Card) is { } person && Others(byPerson[person], row) is { } namesake
                ? new ImportIssue(
                    ImportField.NationalId,
                    $"Aynı ad ve işe giriş tarihi {namesake}. satırda da var. Farklı kişilerse TC kimlik numaralarını yazın.")
                : null;
        }
    }

    /// <summary>Aynı adla aynı gün işe giren birden çok satır, TC'leri farklı olsa da.</summary>
    public static IReadOnlySet<PersonKey> Namesakes(IReadOnlyList<ParsedRow> rows) =>
        rows.Select(row => PersonKey.Of(row.Card)).OfType<PersonKey>().CountBy(person => person)
            .Where(count => count.Value > 1).Select(count => count.Key).ToHashSet();

    private static string? Others(IEnumerable<ParsedRow> group, ParsedRow row)
    {
        var numbers = group.Where(other => other.Number != row.Number).Select(other => other.Number).ToList();
        return numbers.Count == 0 ? null : string.Join(", ", numbers);
    }
}

/// <summary>TC'si yazılmamış kişiyi ayırt etmenin tek yolu: aynı ad ve aynı işe giriş günü.</summary>
public sealed record PersonKey(string Name, DateOnly HireDate)
{
    public static PersonKey? Of(EmployeeCard card) =>
        card.HireDate is { } hired && card.FirstName is not null && card.LastName is not null
            ? Of(card.FirstName, card.LastName, hired)
            : null;

    public static PersonKey Of(string firstName, string lastName, DateOnly hireDate) =>
        new(NameOf(firstName, lastName), hireDate);

    /// <summary>Büyük küçük harf ayrımı olmadan ad ve soyad.</summary>
    public static string NameOf(string firstName, string lastName) => TurkishText.Lower($"{firstName} {lastName}");
}
