using Ekipzen.Domain.Payroll.Payslips;

namespace Ekipzen.Application.Features.Payroll;

/// <summary>
/// Bir bordro programının dışarı verdiği aylık dökümün başlıkları. Yeni bir program yeni bir sınıftır: adı, kısaltmaları ve
/// sütunlarının gerçek anlamı yalnız onun içindedir. Hiçbiri tanınmayan dosya genel başlıklarla okunur.
/// </summary>
/// <remarks>Dosyayı okuyan <see cref="ExternalStatementFile"/>, biçim yalnız ne okunacağını söyler.</remarks>
public interface IExternalStatementFormat
{
    /// <summary>Hepsi aynı satırdaysa dosya bu programındır.</summary>
    IReadOnlyList<string> Signature { get; }

    /// <summary>Kalemi veren sütunlar. Öteki sütunlar, genel listede adı geçse de okunmaz.</summary>
    IReadOnlyList<(StatementLine Line, string Header)> Lines { get; }

    /// <summary>Hiçbir kaleme karşılık gelmeyen ama doluysa kişiye söylenmesi gereken sütunlar.</summary>
    IReadOnlyList<(string Header, string Remark)> Remarks { get; }
}
