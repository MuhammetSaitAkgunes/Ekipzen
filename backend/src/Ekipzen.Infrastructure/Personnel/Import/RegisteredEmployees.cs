using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Personnel;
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

/// <summary>Satırın firmadaki karşılığı.</summary>
/// <param name="Outcome">Karta dokunulmayacaksa satırın sonucu.</param>
/// <param name="SamePersonId">Kişi ve çalışma dönemi kesinse numarası; boş bilgileri tamamlanabilir.</param>
internal sealed record ImportMatch(ImportOutcome Outcome, int? SamePersonId = null);

/// <summary>Firmada kayıtlı olanlar içinde aktarılan satırı arar.</summary>
/// <remarks>
/// Kartın iş bilgileri süren ya da en son çalışma dönemini anlatır. Bu yüzden kişi kesin olsa da işe giriş günü o dönemin
/// değilse karta dokunulmaz: satır eski dönemin ya da yeni bir dönemin bilgisini taşıyor olabilir.
/// </remarks>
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

    private readonly ILookup<string, RegisteredEmployee> _byName = employees
        .ToLookup(e => PersonKey.NameOf(e.FirstName, e.LastName));

    /// <summary>Türkçe harfsiz ya da bitişik yazılmış ad da bulunur ("Aysenur" ile "Ayşe Nur").</summary>
    private readonly ILookup<string, RegisteredEmployee> _bySpelling = employees
        .ToLookup(e => TurkishText.Key($"{e.FirstName} {e.LastName}"));

    public bool HasNationalIds => _byNationalId.Count > 0;

    /// <summary>
    /// Satırların karşılıkları; kayıtlı olmayan <c>null</c>. Biri numarasıyla, öteki eski adıyla aynı karta denk gelen
    /// satırların hangisinin doğru olduğu bilinemez, hiçbiri o karta yazılmaz.
    /// </summary>
    public IReadOnlyList<ImportMatch?> FindAll(IReadOnlyList<ImportEntry> rows, IReadOnlyList<byte[]?> hashes)
    {
        var matches = rows.Zip(hashes, Find).ToList();
        var repeated = matches.Select(match => match?.SamePersonId).OfType<int>()
            .CountBy(id => id).Where(count => count.Value > 1).Select(count => count.Key).ToHashSet();
        return matches.ConvertAll(match => match?.SamePersonId is { } id && repeated.Contains(id)
            ? new ImportMatch(match.Outcome with
            {
                Note = $"{match.Outcome.Note} Dosyada bu kişiye denk gelen birden çok satır var, karta dokunulmadı. Dosyada yalnız birini bırakın.",
            })
            : match);
    }

    /// <summary>Satır kayıtlı biriyse karşılığı, değilse <c>null</c>.</summary>
    private ImportMatch? Find(ImportEntry row, byte[]? nationalIdHash)
    {
        if (_byRequest.TryGetValue(row.RequestId, out var added))
        {
            return new ImportMatch(new ImportOutcome(ImportRowStatus.Added, added.Id));
        }

        var person = PersonKey.Of(row.Card)!;
        return nationalIdHash is not null && _byNationalId.TryGetValue(Convert.ToHexString(nationalIdHash), out var holder)
            ? FoundByNationalId(holder, row.Card)
            : FindByName(person, row.HasNamesake, nationalIdHash);
    }

    private static ImportMatch FoundByNationalId(RegisteredEmployee holder, EmployeeCard card)
    {
        const string reason = "Bu TC kimlik numarasıyla kayıtlı";
        return MayBeNameOf(holder, card)
            ? Registered(holder, reason, card.HireDate!.Value)
            : new ImportMatch(Existing(
                holder, reason, "Adı dosyadakinden farklı, karta dokunulmaz. Numara başkasınınsa kartından düzeltin; aynı kişiyse kartındaki adı dosyadaki gibi yazın."));
    }

    /// <summary>
    /// Numara karta yanlış yazılmış olabilir. Soyadı değişen kişinin adı kalır; yalnız soyadı tutan ise aynı aileden başka biri olabilir.
    /// </summary>
    private static bool MayBeNameOf(RegisteredEmployee employee, EmployeeCard card)
    {
        var written = $"{card.FirstName} {card.LastName}";
        return TurkishText.Words(employee.FirstName).Intersect(TurkishText.Words(written)).Any()
            || TurkishText.Key($"{employee.FirstName} {employee.LastName}") == TurkishText.Key(written);
    }

    private ImportMatch? FindByName(PersonKey person, bool hasNamesake, byte[]? nationalIdHash)
    {
        var namesakes = _byPerson[person].Where(e => MayBeSamePerson(e, nationalIdHash)).ToList();
        if (namesakes is [var namesake] && !hasNamesake)
        {
            return Registered(namesake, "Aynı ad ve işe giriş tarihiyle kayıtlı", person.HireDate);
        }

        if (namesakes.Count > 0)
        {
            return new ImportMatch(new ImportOutcome(
                ImportRowStatus.Existing,
                Note: "Aynı ad ve işe giriş tarihiyle birden çok kişi var, hangisi olduğu belli değil. Hiçbirine dokunulmadı; TC kimlik numarasını kartlarına yazıp yeniden aktarın."));
        }

        // Eklenseydi geri dönen kişinin silinemeyen ikinci bir kartı olurdu; atlanan ise formdan eklenebilir.
        return _byName[person.Name].FirstOrDefault(e => MayBeSamePerson(e, nationalIdHash) && e.LeftBefore(person.HireDate)) is { } left
            ? new ImportMatch(Existing(left, "Aynı adla kayıtlı", $"{Rehire}; başka biriyse formdan ekleyin."))
            : null;
    }

    /// <summary>Eklenecek satır, adı ya da işe girişi başka yazılmış kayıtlı biri olabilir mi? Öyleyse ikinci bir kart açılırdı.</summary>
    public bool HasSimilar(ImportEntry row, byte[]? nationalIdHash) =>
        _bySpelling[TurkishText.Key($"{row.Card.FirstName} {row.Card.LastName}")].Any(e => MayBeSamePerson(e, nationalIdHash));

    /// <summary>İkisinin de numarası varsa ve tutmuyorsa farklı kişilerdir; biri eksikse aynı kişi olabilir.</summary>
    private static bool MayBeSamePerson(RegisteredEmployee employee, byte[]? nationalIdHash) =>
        employee.NationalIdHash is null || nationalIdHash is null;

    private static ImportMatch Registered(RegisteredEmployee employee, string reason, DateOnly hireDate)
    {
        var advice = employee switch
        {
            _ when employee.HireDate == hireDate => string.Empty,
            _ when employee.PastHireDates.Contains(hireDate) => "Satır önceki çalışma dönemini anlatıyor, karta dokunulmaz.",
            _ when employee.LeftBefore(hireDate) => $"{Rehire}.",
            _ => "İşe giriş tarihi karttakinden farklı, karta dokunulmaz.",
        };
        return new ImportMatch(Existing(employee, reason, advice), employee.HireDate == hireDate ? employee.Id : null);
    }

    private static ImportOutcome Existing(RegisteredEmployee employee, string reason, string advice) => new(
        ImportRowStatus.Existing,
        employee.Id,
        $"{reason}: {employee.FirstName} {employee.LastName}{(employee.TerminationDate is null ? string.Empty : " (işten ayrılmış)")}. {advice}".TrimEnd());
}
