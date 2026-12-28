using Ekipzen.Domain.Common;
using Ekipzen.Domain.Personnel;

namespace Ekipzen.Domain.Timesheets;

/// <summary>
/// Çalışma düzeninden, resmî tatilden ve izinlerden çıkarılamayan tek şey: istisna. Ayın kendisi saklanmaz,
/// okunurken hesaplanır (<see cref="EmployeeMonth"/>). Satır yazıldıktan sonra değişmez ve silinmez; yanlış olan geri
/// alınır, yerine yenisi yazılır.
/// </summary>
public sealed class TimesheetEntry : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public required int EmployeeId { get; init; }

    public Employee? Employee { get; private set; }

    /// <summary>Formun kendi numarası; aynı gönderim ikinci bir kayıt açamaz.</summary>
    public required Guid CreationRequestId { get; init; }

    public required TimesheetEntryKind Kind { get; init; }

    public required DateOnly StartDate { get; init; }

    /// <summary>Son gün, dahil. Çalışma tek günlüktür; yemek günü ayın ilk ve son gününü taşır.</summary>
    public required DateOnly EndDate { get; init; }

    /// <summary>Yalnız çalışma kayıtlarında.</summary>
    public int? Minutes { get; init; }

    /// <summary>Yalnız <see cref="TimesheetEntryKind.MealDays"/> kaydında: o ay yemek verilen gün.</summary>
    public int? MealDays { get; init; }

    /// <summary>
    /// <see cref="MissingReasonCatalog"/> kodunun şifreli hali, yalnız eksik günde: gözaltı ve grev gibi nedenler açıkta durmaz.
    /// </summary>
    public string? ReasonProtected { get; init; }

    public string? NoteProtected { get; init; }

    /// <summary>Düzeltmeyse, yerine geçtiği kayıt.</summary>
    public int? ReplacesId { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }

    public DateTime? WithdrawnAtUtc { get; private set; }

    public string? WithdrawnByUserId { get; private set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki kişinin düzeltmesi birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];

    public void Withdraw(DateTime nowUtc, string userId)
    {
        if (WithdrawnAtUtc is not null)
        {
            throw new InvalidOperationException("Kayıt zaten geri alınmış.");
        }

        WithdrawnAtUtc = nowUtc;
        WithdrawnByUserId = userId;
    }
}

public enum TimesheetEntryKind
{
    /// <summary>İzin olmayan, ücreti ödenmeyen günler. Takvim günüdür: aradaki tatiller de içindedir.</summary>
    Absence,

    /// <summary>Haftalık 45 saati aşan çalışma.</summary>
    Overtime,

    /// <summary>Haftası sözleşmeyle 45 saatten kısa olanın, 45 saate kadarki fazla süreli çalışması.</summary>
    ExtraHours,

    /// <summary>Hafta tatili gününde çalışma.</summary>
    RestDayWork,

    /// <summary>Ulusal bayram ya da genel tatil gününde çalışma.</summary>
    HolidayWork,

    /// <summary>O ay yemek verilen gün. Yazılmazsa çalışılan gün sayılır.</summary>
    MealDays,
}

public static class TimesheetEntryKinds
{
    /// <summary>Tek güne dakikasıyla yazılan türler.</summary>
    public static bool IsWork(this TimesheetEntryKind kind) =>
        kind is TimesheetEntryKind.Overtime or TimesheetEntryKind.ExtraHours
            or TimesheetEntryKind.RestDayWork or TimesheetEntryKind.HolidayWork;
}
