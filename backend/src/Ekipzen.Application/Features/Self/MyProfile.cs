using Ekipzen.Application.Common;
using MediatR;

namespace Ekipzen.Application.Features.Self;

/// <summary>
/// Çalışanın kendi kartından gördüğü. TC, IBAN, iletişim ve acil durum bilgisi bilerek yoktur: buradaki işlerin hiçbirinde
/// gerekmez, ele geçen bir oturumda da görünmemeli.
/// </summary>
public sealed record MyProfileDto(string CompanyName, string FirstName, string LastName, string? JobTitle, DateOnly HireDate);

public sealed record GetMyProfileQuery : IRequest<MyProfileDto>;

public interface IMyProfileReader
{
    Task<MyProfileDto> ReadAsync(string companyName, int employeeId, CancellationToken cancellationToken);
}

public sealed class GetMyProfileQueryHandler(IMyProfileReader profiles, ICurrentAccess access, ICurrentEmployee me)
    : IRequestHandler<GetMyProfileQuery, MyProfileDto>
{
    public Task<MyProfileDto> Handle(GetMyProfileQuery request, CancellationToken cancellationToken) =>
        profiles.ReadAsync(access.CompanyName, me.Id, cancellationToken);
}
