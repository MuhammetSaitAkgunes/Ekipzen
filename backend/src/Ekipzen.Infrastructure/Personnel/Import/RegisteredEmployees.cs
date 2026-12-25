using Ekipzen.Application.Features.Personnel.Import;

namespace Ekipzen.Infrastructure.Personnel.Import;

/// <param name="PastHireDates">Önceki çalışma dönemlerinin işe giriş günleri.</param>
internal sealed record RegisteredEmployee(
    int Id,
    Guid RequestId,
    byte[]? NationalIdHash,
    string FirstName,
    string LastName,
    DateOnly HireDate,
    DateOnly? TerminationDate,
    IReadOnlyList<DateOnly> PastHireDates)
{
    /// <summary>Dosyadaki işe giriş, kayıtlı ayrılıştan sonra: kişi geri dönmüş olabilir.</summary>
    public bool LeftBefore(DateOnly hireDate) => TerminationDate < hireDate;
}

/// <summary>Firmada kayıtlı olanlar içinde aktarılan satırı arar.</summary>
internal sealed class RegisteredEmployees(IReadOnlyList<RegisteredEmployee> employees)
{
    private const string Rehire = "Geri döndüyse kartını açıp yeniden işe alın";

    private readonly Dictionary<Guid, RegisteredEmployee> _byRequest = employees.ToDictionary(e => e.RequestId);

    private readonly Dictionary<string, RegisteredEmployee> _byNationalId = employees
        .Where(e => e.NationalIdHash is not null)
        .ToDictionary(e => Convert.ToHexString(e.NationalIdHash!));

    /// <summary>Eski bir dosya, sonra yeniden işe alınmış kişiyi önceki giriş gününden tanır.</summary>
    private readonly ILookup<PersonKey, RegisteredEmployee> _byPerson = employees
        .SelectMany(e => e.PastHireDates.Append(e.HireDate).Select(hired => (Employee: e, Hired: hired)))
        .ToLookup(p => PersonKey.Of(p.Employee.FirstName, p.Employee.LastName, p.Hired), p => p.Employee);

    private readonly ILookup<string, RegisteredEmployee> _leftByName = employees
        .Where(e => e.TerminationDate is not null)
        .ToLookup(e => PersonKey.NameOf(e.FirstName, e.LastName));

    public bool HasNationalIds => _byNationalId.Count > 0;

    /// <summary>Satır zaten kayıtlıysa sonucu, değilse <c>null</c>.</summary>
    public ImportOutcome? Find(ImportEntry row, byte[]? nationalIdHash)
    {
        if (_byRequest.TryGetValue(row.RequestId, out var added))
        {
            return new ImportOutcome(ImportRowStatus.Added, added.Id);
        }

        var person = PersonKey.Of(row.Card)!;
        if (nationalIdHash is not null
            && _byNationalId.TryGetValue(Convert.ToHexString(nationalIdHash), out var holder))
        {
            return Existing(
                holder,
                "Bu TC kimlik numarasıyla kayıtlı",
                holder.LeftBefore(person.HireDate) ? $" {Rehire}." : string.Empty);
        }

        if (_byPerson[person].FirstOrDefault(MayBeSamePerson) is { } namesake)
        {
            return Existing(namesake, "Aynı ad ve işe giriş tarihiyle kayıtlı");
        }

        // Eklenseydi geri dönen kişinin silinemeyen ikinci bir kartı olurdu; atlanan ise formdan eklenebilir.
        return _leftByName[person.Name].FirstOrDefault(e => MayBeSamePerson(e) && e.LeftBefore(person.HireDate)) is { } left
            ? Existing(left, "Aynı adla kayıtlı", $" {Rehire}; başka biriyse formdan ekleyin.")
            : null;

        // İkisinin de numarası varsa ve tutmuyorsa farklı kişilerdir; biri eksikse aynı kişi olabilir.
        bool MayBeSamePerson(RegisteredEmployee e) => e.NationalIdHash is null || nationalIdHash is null;
    }

    private static ImportOutcome Existing(RegisteredEmployee employee, string reason, string advice = "") => new(
        ImportRowStatus.Existing,
        employee.Id,
        $"{reason}: {employee.FirstName} {employee.LastName}"
        + $"{(employee.TerminationDate is null ? string.Empty : " (işten ayrılmış)")}.{advice}");
}
