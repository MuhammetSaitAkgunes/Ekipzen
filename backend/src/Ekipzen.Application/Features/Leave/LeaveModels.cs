using Ekipzen.Domain.Leave;

namespace Ekipzen.Application.Features.Leave;

/// <param name="Version">Karar verirken ve iptal ederken geri gönderilir.</param>
/// <param name="Leave">Talebin alanları.</param>
/// <param name="Status">Durumu.</param>
/// <param name="Days">
/// Onaylandıysa o anda sayılan, bekliyorsa bugünkü düzenle sayılacak gün. Reddedilende ve sayılamayanda boş.
/// </param>
/// <param name="LegalLimit">Kanundaki süre, takvim günü. Aşılması engellenmez, ekran uyarır.</param>
/// <param name="Reason">Reddin ya da iptalin gerekçesi, firmanın kendi notu.</param>
/// <param name="Unreadable">Kayıt bu firmanın anahtarlarıyla açılamadı; tür ve metinler boştur.</param>
public sealed record LeaveRequestDto(
    int Id, byte[] Version, LeaveDetails Leave, LeaveRequestStatus Status, decimal? Days, int? LegalLimit, string? Reason,
    bool Unreadable = false)
{
    /// <summary>Talebi çalışan kendi girişinden açtı; notu da onundur.</summary>
    public bool RequestedByEmployee { get; init; }

    /// <summary>Reddederken ya da iptal ederken çalışana yazılan açıklama; o da okur.</summary>
    public string? MessageToEmployee { get; init; }

    /// <summary>Gerekçe ve türü ele veren kanunî süre sağlık bilgisi taşıyabilir; günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(LeaveRequestDto);
}

/// <param name="Accounts">Çalışma dönemlerinin izin hesapları, en yenisi önce.</param>
/// <param name="Requests">Bütün talepler, en yeni tarihli önce.</param>
public sealed record EmployeeLeaveDto(IReadOnlyList<LeaveAccountDto> Accounts, IReadOnlyList<LeaveRequestDto> Requests);

/// <param name="Start">Dönemin ilk günü.</param>
/// <param name="End">Son çalışma günü; süren dönemde boş.</param>
/// <param name="Available">Bugün, biten dönemde son günde, kalan izin. İleri tarihli onaylı izinler düşülmüştür.</param>
/// <param name="LacksOpening">Kayıttan önceki yılların kullanımı bilinmiyor; bakiye olduğundan yüksek olabilir.</param>
/// <param name="Entries">Defterin satırları, eskiden yeniye.</param>
public sealed record LeaveAccountDto(
    DateOnly Start, DateOnly? End, decimal Available, bool LacksOpening, IReadOnlyList<LeaveEntryDto> Entries);

/// <param name="Kind">Boşsa satır hizmet yılının kazandırdığı izindir.</param>
/// <param name="Balance">Bu satırdan sonraki bakiye.</param>
/// <param name="ServiceYear">Kazanılan izinde tamamlanan hizmet yılı.</param>
public sealed record LeaveEntryDto(
    DateOnly Date, LeaveMovementKind? Kind, decimal Days, decimal Balance, int? ServiceYear, int? LeaveRequestId, string? Note)
{
    /// <summary>Açıklama sağlık bilgisi taşıyabilir.</summary>
    public override string ToString() => nameof(LeaveEntryDto);
}

/// <summary>Firmanın izin listesinde bir satır.</summary>
public sealed record CompanyLeaveDto(int EmployeeId, string FirstName, string LastName, LeaveRequestDto Request);

/// <param name="PendingDays">Onay bekleyen yıllık izinlerin günü.</param>
public sealed record LeaveBalanceDto(
    int EmployeeId, string FirstName, string LastName, DateOnly HireDate, decimal Available, decimal PendingDays, bool LacksOpening);
