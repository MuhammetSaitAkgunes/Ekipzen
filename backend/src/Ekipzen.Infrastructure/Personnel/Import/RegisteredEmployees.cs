using Ekipzen.Application.Features.Personnel.Import;

namespace Ekipzen.Infrastructure.Personnel.Import;

internal sealed record RegisteredEmployee(
    int Id, Guid RequestId, byte[]? NationalIdHash, string FirstName, string LastName, DateOnly HireDate, bool HasLeft);

/// <summary>Firmada kayıtlı olanlar içinde aktarılan satırı arar.</summary>
internal sealed class RegisteredEmployees(IReadOnlyList<RegisteredEmployee> employees)
{
    private readonly Dictionary<Guid, RegisteredEmployee> _byRequest = employees.ToDictionary(e => e.RequestId);

    private readonly Dictionary<string, RegisteredEmployee> _byNationalId = employees
        .Where(e => e.NationalIdHash is not null)
        .ToDictionary(e => Convert.ToHexString(e.NationalIdHash!));

    private readonly ILookup<PersonKey, RegisteredEmployee> _byPerson = employees
        .ToLookup(e => PersonKey.Of(e.FirstName, e.LastName, e.HireDate));

    public bool HasNationalIds => _byNationalId.Count > 0;

    /// <summary>Satır zaten kayıtlıysa sonucu, değilse <c>null</c>.</summary>
    public ImportOutcome? Find(ImportEntry row, byte[]? nationalIdHash)
    {
        if (_byRequest.TryGetValue(row.RequestId, out var added))
        {
            return new ImportOutcome(ImportRowStatus.Added, added.Id);
        }

        if (nationalIdHash is not null
            && _byNationalId.TryGetValue(Convert.ToHexString(nationalIdHash), out var holder))
        {
            return Existing(holder, "Bu TC kimlik numarasıyla kayıtlı");
        }

        // İkisinin de numarası varsa ve tutmuyorsa farklı kişilerdir; biri eksikse aynı kişi olabilir.
        return _byPerson[PersonKey.Of(row.Card)!]
            .FirstOrDefault(e => e.NationalIdHash is null || nationalIdHash is null) is { } namesake
            ? Existing(namesake, "Aynı ad ve işe giriş tarihiyle kayıtlı")
            : null;
    }

    private static ImportOutcome Existing(RegisteredEmployee employee, string reason) => new(
        ImportRowStatus.Existing,
        employee.Id,
        $"{reason}: {employee.FirstName} {employee.LastName}{(employee.HasLeft ? " (işten ayrılmış)" : string.Empty)}.");
}
