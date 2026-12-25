using Ekipzen.Application.Common;
using Ekipzen.Domain.Documents;
using FluentValidation;

namespace Ekipzen.Application.Features.Documents;

/// <summary>Belgenin sonradan düzeltilebilen bilgisi. Dosyanın kendisi değişmez; yanlışsa belge geri çekilir.</summary>
public sealed record DocumentDetails
{
    /// <summary><see cref="DocumentCatalog"/> içindeki kod.</summary>
    public string? Type { get; init; }

    public DateOnly? ExpiresOn { get; init; }

    public string? Description { get; init => field = InputText.Clean(value); }

    /// <summary>Açıklama kişisel bilgi içerebilir; günlüğe düşmemeli.</summary>
    public override string ToString() => nameof(DocumentDetails);
}

public sealed class DocumentDetailsValidator : AbstractValidator<DocumentDetails>
{
    public const int MaxDescriptionLength = 200;

    private static readonly DateOnly Earliest = new(2000, 1, 1);
    private static readonly DateOnly Latest = new(2100, 1, 1);

    public DocumentDetailsValidator()
    {
        RuleFor(x => x.Type).Must(code => DocumentCatalog.Find(code) is not null).WithMessage("Belge türünü seçin.");
        RuleFor(x => x.ExpiresOn).InclusiveBetween(Earliest, Latest)
            .WithMessage("Son tarihi kontrol edin; yıl dört haneli olmalı.");
        RuleFor(x => x.Description).MaximumLength(MaxDescriptionLength).MustBeReadable().WithName("Açıklama");
    }
}
