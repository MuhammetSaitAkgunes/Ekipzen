using System.Security.Cryptography;
using Ekipzen.Application.Features.Timesheets;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Leave;
using Ekipzen.Infrastructure.Personnel;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Timesheets;

/// <summary>Puantaj kaydının satırı ile gösterilen hali arasındaki tek eşleme; neden ve not burada şifrelenir ve açılır.</summary>
public sealed class TimesheetMapper(PersonalDataProtector protector, LeaveMapper leaves, ILogger<TimesheetMapper> logger)
{
    private const string Reason = "Timesheet.Reason";
    private const string Note = "Timesheet.Note";

    public string? ProtectReason(string? code) => protector.Protect(code, Reason);

    public string? ProtectNote(string? note) => protector.Protect(note, Note);

    public TimesheetEntryDetails ReadDetails(TimesheetEntry entry) => Shape(entry) with
    {
        Reason = protector.Unprotect(entry.ReasonProtected, Reason),
        Note = protector.Unprotect(entry.NoteProtected, Note),
    };

    /// <summary>
    /// Şifresi çözülemeyen kayıt da gelir, nedeni boş ve işaretli: listeden düşseydi gün çalışılmış sanılırdı.
    /// </summary>
    public TimesheetEntryDto ToDto(TimesheetEntry entry)
    {
        try
        {
            return new TimesheetEntryDto(entry.Id, entry.Version, ReadDetails(entry));
        }
        catch (CryptographicException ex)
        {
            logger.LogError(ex, "{TimesheetEntryId} numaralı puantaj kaydı bu firmanın anahtarlarıyla açılamadı.", entry.Id);
            return new TimesheetEntryDto(entry.Id, entry.Version, Shape(entry), Unreadable: true);
        }
    }

    public static MonthEntry ToSource(TimesheetEntryDto entry) => new(
        entry.Id, entry.Entry.Kind!.Value, entry.Entry.StartDate!.Value, entry.Entry.EndDate!.Value,
        entry.Entry.Minutes ?? 0, entry.Entry.MealDays ?? 0, MissingReasonCatalog.Find(entry.Entry.Reason));

    /// <summary>Türü açılamayan izin, günü belirsiz bırakır; ayın geri kalanı yine okunur.</summary>
    public MonthLeave ToSource(LeaveRequest leave) => new(
        leave.StartDate, leave.EndDate, ReadTypeOrNull(leave), leave.Status == LeaveRequestStatus.Pending);

    private LeaveType? ReadTypeOrNull(LeaveRequest leave)
    {
        try
        {
            return leaves.ReadType(leave);
        }
        catch (CryptographicException)
        {
            // Günlüğe izin listesinin eşlemesi yazar.
            return null;
        }
    }

    private static TimesheetEntryDetails Shape(TimesheetEntry entry) => new()
    {
        Kind = entry.Kind,
        StartDate = entry.StartDate,
        EndDate = entry.EndDate,
        Minutes = entry.Minutes,
        MealDays = entry.MealDays,
    };
}
