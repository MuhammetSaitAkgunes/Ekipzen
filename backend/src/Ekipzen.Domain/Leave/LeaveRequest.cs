using Ekipzen.Domain.Common;
using Ekipzen.Domain.Personnel;

namespace Ekipzen.Domain.Leave;

/// <summary>
/// Bir personelin izin talebi ve kararı. Tarihleri tek bir çalışma döneminin içindedir; kayıt o döneme aittir.
/// Silinmez: vazgeçilen de reddedilen de durur.
/// </summary>
public sealed class LeaveRequest : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public required int EmployeeId { get; init; }

    public Employee? Employee { get; private set; }

    /// <summary>Formun kendi numarası; aynı gönderim ikinci bir talep açamaz.</summary>
    public required Guid CreationRequestId { get; init; }

    /// <summary><see cref="LeaveCatalog"/> kodunun şifreli hali: rapor ve analık gibi türler sağlık bilgisidir.</summary>
    public required string TypeProtected { get; init; }

    /// <summary>Yıllık izin mi? Türün açıkta duran tek yanı; bakiye bununla bulunur.</summary>
    public required bool IsAnnual { get; init; }

    public required DateOnly StartDate { get; init; }

    /// <summary>İznin son günü; kişi ertesi gün işe döner.</summary>
    public required DateOnly EndDate { get; init; }

    public string? NoteProtected { get; init; }

    public LeaveRequestStatus Status { get; private set; }

    /// <summary>
    /// Onaylandığı anda sayılan gün. Onaydan önce boştur; düzen sonradan değişse de bu değişmez, iptalde aynısı geri döner.
    /// </summary>
    public decimal? Days { get; private set; }

    public required DateTime CreatedAtUtc { get; init; }

    public required string CreatedByUserId { get; init; }

    public DateTime? DecidedAtUtc { get; private set; }

    public string? DecidedByUserId { get; private set; }

    public DateTime? CancelledAtUtc { get; private set; }

    public string? CancelledByUserId { get; private set; }

    /// <summary>Reddin ya da iptalin gerekçesi. Firmanın kendi notudur, çalışana gösterilmez.</summary>
    public string? ReasonProtected { get; private set; }

    /// <summary>Talebi çalışan kendi girişinden açtı. Yalnız böyle bir talebin notu ona geri gösterilir.</summary>
    public bool RequestedByEmployee { get; init; }

    /// <summary>Karar verenin çalışana yazdığı açıklama; çalışan okur.</summary>
    public string? MessageToEmployeeProtected { get; private set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki kişinin kararı birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];

    public void Approve(decimal days, DateTime nowUtc, string userId)
    {
        Decide(LeaveRequestStatus.Approved, nowUtc, userId);
        Days = days;
    }

    public void Reject(LeaveClosingTexts texts, DateTime nowUtc, string userId)
    {
        Decide(LeaveRequestStatus.Rejected, nowUtc, userId);
        Write(texts);
    }

    /// <summary>Bekleyen talepten vazgeçilir ya da onaylı izin iptal edilir.</summary>
    public void Cancel(LeaveClosingTexts texts, DateTime nowUtc, string userId)
    {
        if (Status is not (LeaveRequestStatus.Pending or LeaveRequestStatus.Approved))
        {
            throw new InvalidOperationException("Yalnız bekleyen ya da onaylı izin iptal edilir.");
        }

        Status = LeaveRequestStatus.Cancelled;
        CancelledAtUtc = nowUtc;
        CancelledByUserId = userId;
        Write(texts);
    }

    private void Write(LeaveClosingTexts texts) =>
        (ReasonProtected, MessageToEmployeeProtected) = (texts.ReasonProtected, texts.MessageToEmployeeProtected);

    private void Decide(LeaveRequestStatus decision, DateTime nowUtc, string userId)
    {
        if (Status != LeaveRequestStatus.Pending)
        {
            throw new InvalidOperationException("Karar yalnız bekleyen talebe verilir.");
        }

        Status = decision;
        DecidedAtUtc = nowUtc;
        DecidedByUserId = userId;
    }
}

public enum LeaveRequestStatus
{
    Pending,
    Approved,
    Rejected,
    Cancelled,
}

/// <summary>Reddin ya da iptalin şifreli metinleri.</summary>
/// <param name="ReasonProtected">Firmanın kendi notu.</param>
/// <param name="MessageToEmployeeProtected">Çalışanın okuyacağı açıklama.</param>
public sealed record LeaveClosingTexts(string? ReasonProtected, string? MessageToEmployeeProtected);
