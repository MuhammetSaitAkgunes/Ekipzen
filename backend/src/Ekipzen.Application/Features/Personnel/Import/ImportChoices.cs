using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using FluentValidation;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>
/// Kişinin önizlemede ekledikleri. Çalışma şekli ile sigorta ve vergi durumu, dosyada yazmayan herkese uygulanır; dosyanın
/// yazdığının yerine geçmez.
/// </summary>
public sealed record ImportChoices
{
    /// <summary>Dosyadaki ücretin geçerli olduğu ilk ay.</summary>
    public DateOnly? WageFrom { get; init; }

    /// <summary>Tek sütundaki adın kaç kelimesi soyaddır; satır numarasına göre. Yazılmayan satırda bir.</summary>
    public IReadOnlyDictionary<int, int> SurnameWords { get; init; } = new Dictionary<int, int>();

    public WorkType? WorkType { get; init; }

    public PayrollStatusValues Status { get; init; } = new(null, null, null, null);

    /// <summary>Engellilik günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(ImportChoices);
}

internal static class BulkStatus
{
    /// <summary>Bu değerler o sigorta durumundaki kişiye uyar mı? Durum söylenmemişse değerler olağan sigortalı içindir.</summary>
    public static bool FitsInsurance(this PayrollStatusValues values, InsuranceStatus? insurance) =>
        insurance is null || insurance == (values.Insurance ?? InsuranceStatus.FullCoverage);
}

public sealed class ImportChoicesValidator : AbstractValidator<ImportChoices>
{
    public ImportChoicesValidator(TimeProvider clock)
    {
        When(x => x.WageFrom is not null, () => RuleFor(x => x.WageFrom!.Value).MustBePayMonth(clock));
        RuleFor(x => x.SurnameWords).Must(words => words.Values.All(count => count > 0)).WithMessage("Soyad en az bir kelimedir.");
        RuleFor(x => x.WorkType).IsInEnum().WithMessage("Çalışma şekli geçersiz.");
        RuleFor(x => x.Status).MustBePayrollStatus();
    }
}
