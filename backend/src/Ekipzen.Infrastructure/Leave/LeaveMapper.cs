using System.Security.Cryptography;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Domain.Leave;
using Ekipzen.Infrastructure.Personnel;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Leave;

/// <summary>İznin satırı ile gösterilen hali arasındaki tek eşleme; tür ve metinler burada şifrelenir ve açılır.</summary>
public sealed class LeaveMapper(PersonalDataProtector protector, ILogger<LeaveMapper> logger)
{
    private const string Type = "Leave.Type";
    private const string Note = "Leave.Note";
    private const string Reason = "Leave.Reason";
    private const string MessageToEmployee = "Leave.MessageToEmployee";
    private const string MovementNote = "Leave.MovementNote";

    public string ProtectType(LeaveType type) => protector.Protect(type.Code, Type)!;

    public string? ProtectNote(string? note) => protector.Protect(note, Note);

    public LeaveClosingTexts Protect(LeaveClosingNotes notes) => new(
        protector.Protect(notes.Reason, Reason), protector.Protect(notes.MessageToEmployee, MessageToEmployee));

    public string? ProtectMovementNote(string? note) => protector.Protect(note, MovementNote);

    public LeaveType ReadType(LeaveRequest request) => LeaveCatalog.Find(protector.Unprotect(request.TypeProtected, Type))
        ?? throw new InvalidOperationException($"{request.Id} numaralı iznin türü katalogda yok.");

    public LeaveDetails ReadDetails(LeaveRequest request) => new()
    {
        Type = ReadType(request).Code,
        StartDate = request.StartDate,
        EndDate = request.EndDate,
        Note = protector.Unprotect(request.NoteProtected, Note),
    };

    public LeaveAdjustment ReadAdjustment(LeaveMovement movement) => new()
    {
        Kind = movement.Kind,
        Date = movement.Date,
        Days = movement.Days,
        Note = protector.Unprotect(movement.NoteProtected, MovementNote),
    };

    /// <summary>
    /// Şifresi çözülemeyen kayıt da gelir, türü boş ve işaretli: listeden düşseydi izin hiç yokmuş sanılırdı, hata
    /// verseydi öteki izinlere de ulaşılamazdı.
    /// </summary>
    /// <param name="request">İznin satırı.</param>
    /// <param name="days">Bekleyen iznin gününü saymak için.</param>
    public LeaveRequestDto ToDto(LeaveRequest request, LeaveDays days)
    {
        try
        {
            var type = ReadType(request);
            var counted = request.Status == LeaveRequestStatus.Pending
                ? days.Count(type, request.StartDate, request.EndDate)
                : request.Days;
            return new LeaveRequestDto(
                request.Id, request.Version, ReadDetails(request), request.Status, counted,
                type.LimitOn(request.StartDate), protector.Unprotect(request.ReasonProtected, Reason))
            {
                RequestedByEmployee = request.RequestedByEmployee,
                MessageToEmployee = protector.Unprotect(request.MessageToEmployeeProtected, MessageToEmployee),
            };
        }
        catch (CryptographicException ex)
        {
            logger.LogError(ex, "{LeaveRequestId} numaralı iznin kaydı bu firmanın anahtarlarıyla açılamadı.", request.Id);
            var dates = new LeaveDetails { StartDate = request.StartDate, EndDate = request.EndDate };
            return new LeaveRequestDto(
                request.Id, request.Version, dates, request.Status, request.Days, LegalLimit: null, Reason: null, Unreadable: true)
            {
                RequestedByEmployee = request.RequestedByEmployee,
            };
        }
    }

    public LeaveEntryDto ToDto(LeaveEntry entry) => new(
        entry.Date, entry.Movement?.Kind, entry.Days, entry.Balance, entry.ServiceYear, entry.Movement?.LeaveRequestId,
        entry.Movement is { } movement ? ReadNote(movement) : null);

    private string? ReadNote(LeaveMovement movement)
    {
        try
        {
            return protector.Unprotect(movement.NoteProtected, MovementNote);
        }
        catch (CryptographicException ex)
        {
            logger.LogError(ex, "{LeaveMovementId} numaralı izin hareketinin açıklaması açılamadı.", movement.Id);
            return "Açıklama açılamadı.";
        }
    }
}
