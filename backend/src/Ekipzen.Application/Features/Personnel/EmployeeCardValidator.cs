using Ekipzen.Application.Common;
using FluentValidation;

namespace Ekipzen.Application.Features.Personnel;

/// <summary>
/// Kartın bütün kuralları; formdan gelen de dosyadan aktarılan da bunlara uyar. Zorunlu olan yalnız ad,
/// soyad ve işe giriş tarihidir: eksik bilgili personel de kaydedilir, eksiği sonra tamamlanır.
/// </summary>
/// <remarks>Mesajlar girilen değeri yinelemez; yanıta ve günlüğe TC ya da IBAN düşmez.</remarks>
public sealed class EmployeeCardValidator : AbstractValidator<EmployeeCard>
{
    private const string PhonePattern = @"^\+?[0-9 ()/-]{7,31}$";
    private const string PhoneMessage = "Telefon yalnız rakam, boşluk ve + ( ) - / içerebilir.";

    private static readonly DateOnly Earliest = new(1920, 1, 1);

    public EmployeeCardValidator(TimeProvider clock)
    {
        IdentityRules(clock);
        ContactRules();
        JobRules(clock);
    }

    private void IdentityRules(TimeProvider clock)
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100).WithName("Ad");
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100).WithName("Soyad");
        RuleFor(x => x.NationalId)
            .Must(id => id is null || IdentityNumbers.IsNationalId(id))
            .WithMessage("TC kimlik numarası geçersiz. 11 haneyi kontrol edin.");
        RuleFor(x => x.BirthDate)
            .Must(date => date is null || (date >= Earliest && date < clock.TodayInTurkey()))
            .WithMessage("Doğum tarihi geçersiz.");
        RuleFor(x => x.EducationLevel).IsInEnum().WithMessage("Öğrenim durumu geçersiz.");
        RuleFor(x => x.Iban)
            .Must(iban => iban is null || IdentityNumbers.IsTurkishIban(iban))
            .WithMessage("IBAN geçersiz. TR ile başlayan 26 karakteri kontrol edin.");
    }

    private void ContactRules()
    {
        RuleFor(x => x.Phone).Matches(PhonePattern).WithMessage(PhoneMessage);
        RuleFor(x => x.Email).EmailAddress().WithMessage("E-posta adresi geçersiz.").MaximumLength(256).WithName("E-posta");
        RuleFor(x => x.Address).MaximumLength(500).WithName("Adres");
        RuleFor(x => x.EmergencyContactName).MaximumLength(200).WithName("Acil durumda aranacak kişi");
        RuleFor(x => x.EmergencyContactPhone).Matches(PhonePattern).WithMessage(PhoneMessage);
    }

    private void JobRules(TimeProvider clock)
    {
        // İşe giriş bildirgesi işe başlamadan önce verilir; ileri tarih olağandır, yıl hatası değildir.
        RuleFor(x => x.HireDate)
            .NotNull().WithMessage("İşe giriş tarihi yazılmalı.")
            .Must(date => date is null || (date >= Earliest && date <= clock.TodayInTurkey().AddYears(1)))
            .WithMessage("İşe giriş tarihi geçersiz.");
        RuleFor(x => x.TerminationDate)
            .Must((card, date) => date is null || card.HireDate is null || date >= card.HireDate)
            .WithMessage("İşten ayrılış tarihi işe giriş tarihinden önce olamaz.")
            .Must(date => date is null || date <= clock.TodayInTurkey())
            .WithMessage("İşten ayrılış tarihi ileride olamaz. Kişi ayrılınca yazın.");
        RuleFor(x => x.JobTitle).MaximumLength(150).WithName("Görev");
        RuleFor(x => x.Department).MaximumLength(150).WithName("Bölüm");
        RuleFor(x => x.OccupationCode)
            .Matches(@"^[0-9]{4}\.[0-9]{2}$").WithMessage("SGK meslek kodu 2411.05 biçiminde yazılmalı.");
        RuleFor(x => x.ContractType).IsInEnum().WithMessage("Sözleşme türü geçersiz.");
        RuleFor(x => x.WorkType).IsInEnum().WithMessage("Çalışma şekli geçersiz.");
    }
}
