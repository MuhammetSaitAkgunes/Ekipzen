using Ekipzen.Domain.Common;
using Ekipzen.Domain.Platform;

namespace Ekipzen.Domain.Closing;

/// <summary>
/// Firma yetkilisinin bir ayı onaylayıp kapatması. Kapanan ayın sayıları <see cref="ClosedEmployee"/> satırlarında donar.
/// Yeniden açılınca satır silinmez, <see cref="ReopenedAtUtc"/> yazılır ve onay düşer; ay yeniden kapatılınca yeni satır
/// eklenir. Bu yüzden ayın geçmişi satırların kendisidir.
/// </summary>
public sealed class MonthClosing : ITenantScoped
{
    private readonly List<ClosedEmployee> _people = [];

    public int Id { get; private set; }

    public int TenantId { get; private set; }

    /// <summary>Ayın ilk günü.</summary>
    public required DateOnly Month { get; init; }

    /// <summary>Kapatma isteğinin kendi numarası; aynı gönderim ayı ikinci kez kapatamaz.</summary>
    public required Guid CreationRequestId { get; init; }

    public required DateTime ClosedAtUtc { get; init; }

    public required string ClosedByUserId { get; init; }

    /// <summary>O andaki adı: hesap platform veritabanındadır ve sonradan değişebilir.</summary>
    public required string ClosedByName { get; init; }

    public DateTime? ReopenedAtUtc { get; private set; }

    public string? ReopenedByUserId { get; private set; }

    public string? ReopenedByName { get; private set; }

    public AccessRole? ReopenedByRole { get; private set; }

    /// <summary>Kişi adı ya da sağlık bilgisi geçebilir, açık durmaz.</summary>
    public string? ReopenReasonProtected { get; private set; }

    public IReadOnlyList<ClosedEmployee> People => _people;

    public bool IsInForce => ReopenedAtUtc is null;

    public void Freeze(int employeeId, string recordProtected) =>
        _people.Add(new ClosedEmployee { EmployeeId = employeeId, RecordProtected = recordProtected });

    public void Reopen(DateTime nowUtc, ClosingActor actor, string reasonProtected)
    {
        if (!IsInForce)
        {
            throw new InvalidOperationException("Bu kapanış zaten geri açılmış.");
        }

        ReopenedAtUtc = nowUtc;
        (ReopenedByUserId, ReopenedByName, ReopenedByRole) = (actor.UserId, actor.Name, actor.Role);
        ReopenReasonProtected = reasonProtected;
    }
}

/// <summary>Ayı kapatan ya da açan kişi, o andaki adı ve rolüyle.</summary>
public sealed record ClosingActor(string UserId, string Name, AccessRole Role);

/// <summary>
/// Kapanışta bir personelin donmuş ayı. Satır yazıldıktan sonra değişmez; ay yeniden kapatılınca yeni kapanışın satırı yazılır.
/// </summary>
public sealed class ClosedEmployee : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public int MonthClosingId { get; private set; }

    public required int EmployeeId { get; init; }

    /// <summary>
    /// <see cref="ClosedPerson"/>, bütünüyle şifreli: içinde ücret, izin türü, eksik gün nedeni, engellilik derecesi ve ayrılış
    /// nedeni vardır.
    /// </summary>
    public required string RecordProtected { get; init; }
}
