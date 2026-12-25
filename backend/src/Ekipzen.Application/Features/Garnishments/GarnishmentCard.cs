using Ekipzen.Application.Common;
using Ekipzen.Domain.Garnishments;

namespace Ekipzen.Application.Features.Garnishments;

/// <summary>
/// İcra kaydının alanları; ekleme, düzeltme ve okumada aynıdır. Sıra burada değildir, bütün dosyalara
/// birden verilir (<see cref="ReorderGarnishmentsCommand"/>).
/// </summary>
public sealed record GarnishmentCard
{
    /// <summary>İcra yazısının belge kataloğundaki kodu.</summary>
    public const string LetterDocumentType = "wage_attachment";

    /// <summary>Yazıyı gönderen icra dairesi ya da kurum.</summary>
    public string? Office { get; init => field = InputText.Clean(value); }

    public string? FileNumber { get; init => field = InputText.Clean(value); }

    public string? Creditor { get; init => field = InputText.Clean(value); }

    /// <summary>Yazının özlük arşivindeki belge numarası (<see cref="LetterDocumentType"/> türünde).</summary>
    public int? DocumentId { get; init; }

    /// <summary>Yazının işverene tebliğ edildiği gün.</summary>
    public DateOnly? ServedOn { get; init; }

    public DeductionType? DeductionType { get; init; }

    public decimal? DebtAmount { get; init; }

    /// <summary>"1/4" ya da "%25" yazılır, "1/4" biçiminde saklanır ve okunur.</summary>
    public string? Rate { get; init => field = DeductionRate.Normalize(InputText.Clean(value)); }

    /// <summary>Her ay kesilecek sabit tutar.</summary>
    public decimal? MonthlyAmount { get; init; }

    public GarnishmentStatus? Status { get; init; }

    public DateOnly? ClosedOn { get; init; }

    /// <summary>Record'un kendi metni bütün alanları yazar; borç bilgisi günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(GarnishmentCard);
}
