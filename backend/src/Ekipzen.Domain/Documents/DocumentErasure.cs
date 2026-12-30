using Ekipzen.Domain.Common;
using Ekipzen.Domain.Personnel;

namespace Ekipzen.Domain.Documents;

/// <summary>
/// Saklama süresi dolduğu için kalıcı olarak silinen bir belgenin kaydı. Belgenin adı, açıklaması ve kişinin adı burada
/// durmaz; yalnız kimin hangi türden belgesinin, kimin onayıyla, ne zaman silindiğini söyler.
/// </summary>
/// <remarks>
/// Silme iki adımdır. Onayla birlikte belgenin okunan her şeyi veritabanından silinir ve bu satır yazılır; dosya ardından
/// diskten kaldırılır. Arada kesilirse <see cref="FileRemovedAtUtc"/> boş kalır: belge hiçbir yerden açılmaz, dosyanın
/// kaldırılması yinelenebilir. Satırda sonradan yalnız bu alan dolar, veritabanı başkasına izin vermez.
/// </remarks>
public sealed class DocumentErasure : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public required int EmployeeId { get; init; }

    public Employee? Employee { get; private set; }

    /// <summary>Arşivdeki belge. Arşive girmemiş bir gönderi silindiyse boştur.</summary>
    public int? DocumentId { get; init; }

    /// <summary>Çalışanın gönderdiği, arşive girmemiş belge. Arşivden silindiyse boştur.</summary>
    public int? SubmissionId { get; init; }

    public required string TypeCode { get; init; }

    /// <summary>Diskteki dosyanın adı; içeriği ve sahibi hakkında bir şey söylemez.</summary>
    public required Guid FileId { get; init; }

    /// <summary>Silindiği gün hesaplanan, saklanması gereken son gün.</summary>
    public required DateOnly KeptUntil { get; init; }

    public required DateTime ApprovedAtUtc { get; init; }

    public required string ApprovedByUserId { get; init; }

    public required string ApprovedByName { get; init; }

    public required string ApprovedByEmail { get; init; }

    /// <summary>Boşsa dosya henüz diskten kaldırılamadı.</summary>
    public DateTime? FileRemovedAtUtc { get; private set; }
}
