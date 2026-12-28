using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Leave;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Application.Features.Timesheets;

/// <param name="Version">Geri alırken ve düzeltirken geri gönderilir.</param>
/// <param name="Entry">Kaydın alanları.</param>
/// <param name="Unreadable">Kayıt bu firmanın anahtarlarıyla açılamadı; neden ve not boştur.</param>
public sealed record TimesheetEntryDto(int Id, byte[] Version, TimesheetEntryDetails Entry, bool Unreadable = false);

/// <param name="Leave">İzin türünün kodu; günü bir izin belirliyorsa.</param>
/// <param name="Reason">Eksik günün nedeni, adıyla.</param>
/// <param name="WorkedMinutes">Düzenin dışında yazılan çalışma.</param>
public sealed record TimesheetDayDto(
    DateOnly Date, TimesheetDayKind Kind, string? Holiday, string? Leave, string? Reason, int WorkedMinutes)
{
    public override string ToString() => nameof(TimesheetDayDto);
}

/// <param name="IsUnclear">Düzelmeden ay kesinleşmiş sayılamaz. Değilse yalnız uyarıdır.</param>
public sealed record TimesheetIssueDto(TimesheetIssueKind Kind, bool IsUnclear, DateOnly? Date, int? EntryId);

/// <summary>Firmanın ayında bir satır; kayıtların notu ve izinlerin gerekçesi yalnız <see cref="EmployeeTimesheetDto"/> içindedir.</summary>
public sealed record TimesheetRowDto(
    int EmployeeId, string FirstName, string LastName, IReadOnlyList<TimesheetDayDto> Days, TimesheetTotals Totals,
    IReadOnlyList<TimesheetIssueDto> Issues)
{
    public override string ToString() => nameof(TimesheetRowDto);
}

/// <summary>Bir personelin bir ayı.</summary>
/// <param name="Days">Ayın her günü.</param>
/// <param name="Totals">Kapanışın ve bordronun okuyacağı toplamlar.</param>
/// <param name="Issues">Önce belirsiz kalanlar, sonra uyarılar.</param>
/// <param name="Entries">Aya değen, geri alınmamış puantaj kayıtları.</param>
/// <param name="Leaves">Aya değen bekleyen ve onaylı izinler; istirahat raporu da buradadır.</param>
public sealed record EmployeeTimesheetDto(
    int EmployeeId, string FirstName, string LastName, IReadOnlyList<TimesheetDayDto> Days, TimesheetTotals Totals,
    IReadOnlyList<TimesheetIssueDto> Issues, IReadOnlyList<TimesheetEntryDto> Entries, IReadOnlyList<LeaveRequestDto> Leaves)
{
    /// <summary>Ay kapalıysa dolu: günler ve toplamlar donmuş kayıttandır, aya yeni kayıt yazılamaz.</summary>
    public TimesheetClosingDto? Closing { get; init; }

    /// <summary>Kartına göre bu ay çalışıyor ama kapanan ayda yok: kapanıştan sonra eklenmiş.</summary>
    public bool IsLeftOut { get; init; }

    public override string ToString() => nameof(EmployeeTimesheetDto);
}

/// <param name="Unclear">Bütün firmada ayı belirsiz kalan kişi sayısı, süzgeçten bağımsız.</param>
/// <param name="People">O ay en az bir gün çalışan personel, ada göre. Ay kapalıysa kapanışta olanlar.</param>
/// <param name="Closing">Ay kapalıysa dolu; satırlar donmuş kayıttandır.</param>
public sealed record CompanyTimesheetDto(
    int Year, int Month, IReadOnlyList<PublicHoliday> Holidays, int Unclear, PagedResult<TimesheetRowDto> People,
    TimesheetClosingDto? Closing);

/// <param name="ClosedBy">Ayı onaylayıp kapatan firma yetkilisi.</param>
public sealed record TimesheetClosingDto(DateTime ClosedAtUtc, string ClosedBy);
