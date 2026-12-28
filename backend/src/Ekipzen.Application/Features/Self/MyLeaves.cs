using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Domain.Leave;
using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Features.Self;

/// <param name="Available">Bugün kalan yıllık izin; ileri tarihli onaylı izinler düşülmüştür.</param>
/// <param name="PendingDays">Onay bekleyen yıllık izinlerin günü.</param>
/// <param name="LacksOpening">Önceki yılların kullanımı girilmemiş; bakiye olduğundan yüksek olabilir.</param>
/// <param name="Requests">Bütün izinleri, en yeni tarihli önce.</param>
public sealed record MyLeavesDto(
    decimal Available, decimal PendingDays, bool LacksOpening, IReadOnlyList<MyLeaveDto> Requests);

/// <summary>
/// İznin çalışana açık hali. Firmanın gerekçesi (<see cref="LeaveRequestDto.Reason"/>) ve firmanın girdiği izindeki not
/// burada hiç yoktur; yeni bir alan ancak buraya yazılırsa çalışana görünür.
/// </summary>
/// <param name="Type">Tür kodu; kayıt okunamıyorsa boş.</param>
/// <param name="Days">Onaylandıysa düşülen, bekliyorsa düşülecek gün.</param>
/// <param name="Note">Yalnız kendi açtığı talepte, kendi yazdığı not.</param>
/// <param name="Message">Karar verenin ona yazdığı açıklama.</param>
/// <param name="CanTakeBack">Kendi açtığı ve henüz karar verilmemiş talep.</param>
public sealed record MyLeaveDto(
    int Id, byte[] Version, string? Type, DateOnly StartDate, DateOnly EndDate, LeaveRequestStatus Status, decimal? Days,
    string? Note, string? Message, bool CanTakeBack)
{
    public override string ToString() => $"{nameof(MyLeaveDto)} {Id}";

    public static MyLeaveDto From(LeaveRequestDto request) => new(
        request.Id, request.Version, request.Leave.Type, request.Leave.StartDate!.Value, request.Leave.EndDate!.Value,
        request.Status, request.Days,
        request.RequestedByEmployee ? request.Leave.Note : null,
        request.MessageToEmployee,
        request is { RequestedByEmployee: true, Status: LeaveRequestStatus.Pending });
}

public sealed record GetMyLeavesQuery : IRequest<MyLeavesDto>;

/// <param name="RequestId">Form açılırken üretilir, yeniden göndermede değişmez.</param>
public sealed record RequestMyLeaveCommand(Guid RequestId, LeaveDetails Leave) : IRequest<MyLeaveDto>;

/// <param name="Version">Talep okunurken gelen değer.</param>
public sealed record TakeBackMyLeaveCommand(int Id, byte[] Version) : IRequest<MyLeaveDto>;

public sealed class RequestMyLeaveCommandValidator : AbstractValidator<RequestMyLeaveCommand>
{
    public RequestMyLeaveCommandValidator(IValidator<LeaveDetails> leave)
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Leave).NotNull().SetValidator(leave);
    }
}

public sealed class TakeBackMyLeaveCommandValidator : AbstractValidator<TakeBackMyLeaveCommand>
{
    public TakeBackMyLeaveCommandValidator() => RuleFor(x => x.Version).NotEmpty();
}

public sealed class MyLeavesHandler(ILeaveReader reader, ILeaveStore leaves, ICurrentEmployee me) :
    IRequestHandler<GetMyLeavesQuery, MyLeavesDto>,
    IRequestHandler<RequestMyLeaveCommand, MyLeaveDto>,
    IRequestHandler<TakeBackMyLeaveCommand, MyLeaveDto>
{
    public async Task<MyLeavesDto> Handle(GetMyLeavesQuery request, CancellationToken cancellationToken)
    {
        var all = await reader.OfEmployeeAsync(me.Id, cancellationToken);
        var current = all.Accounts[0];
        var pending = all.Requests.Where(r => r.Status == LeaveRequestStatus.Pending && r.Leave.Type == LeaveCatalog.AnnualCode);
        return new MyLeavesDto(
            current.Available, pending.Sum(r => r.Days ?? 0), current.LacksOpening, [.. all.Requests.Select(MyLeaveDto.From)]);
    }

    public async Task<MyLeaveDto> Handle(RequestMyLeaveCommand request, CancellationToken cancellationToken) =>
        MyLeaveDto.From(await leaves.CreateAsync(me.Id, request.RequestId, request.Leave, byEmployee: true, cancellationToken));

    public async Task<MyLeaveDto> Handle(TakeBackMyLeaveCommand request, CancellationToken cancellationToken) =>
        MyLeaveDto.From(await leaves.TakeBackAsync(me.Id, request.Id, request.Version, cancellationToken));
}
