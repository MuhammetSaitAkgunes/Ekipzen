using System.Linq.Expressions;
using Ekipzen.Application.Common;
using Ekipzen.Domain.Personnel;
using FluentValidation;

namespace Ekipzen.Application.Features.Personnel;

/// <summary>
/// Kartın bütün kuralları; formdan gelen de dosyadan aktarılan da bunlara uyar. Zorunlu olan yalnız ad,
/// soyad ve işe giriş tarihidir: eksik bilgili personel de kaydedilir, eksiği sonra tamamlanır.
/// </summary>
/// <remarks>Mesajlar girilen değeri yinelemez; yanıta ve günlüğe TC ya da IBAN düşmez.</remarks>
public sealed class EmployeeCardValidator : AbstractValidator<EmployeeCard>
{
    private const int MinimumPhoneDigits = 7;
    private const int MaximumPhoneLength = 32;

    private static readonly string PhoneMessage =
        $"Telefon rakamla başlamalı, en az {MinimumPhoneDigits} rakam içermeli ve en çok {MaximumPhoneLength} karakter olmalı.";

    private static readonly DateOnly Earliest = new(1920, 1, 1);

    public EmployeeCardValidator(TimeProvider clock)
    {
        IdentityRules(clock);
        ContactRules();
        JobRules(clock);
        BankRules();
        MisplacedNumberRules();
    }

    /// <summary>
    /// Numara nasıl yazıldıysa öyle kalır: nokta, "dahili 12", "(eşi)" gibi ekler olağandır. Baştaki rakam şartı
    /// kaymış bir sütunu ayırır; IBAN buraya girse şifresiz dururdu.
    /// </summary>
    private static bool IsPhone(string? value) => value is null
        || (value.Length <= MaximumPhoneLength
            && (char.IsAsciiDigit(value[0]) || value[0] is '+' or '(')
            && value.Count(char.IsAsciiDigit) >= MinimumPhoneDigits
            && !value.Contains('@')
            && InputText.IsReadable(value));

    /// <summary>
    /// Yanlış kutuya yazılan ya da dosyada sütunu kayan TC ve IBAN şifrelenmeden kaydedilirdi. Yalnız sağlaması tutan
    /// numara yakalanır; olağan bir telefon ya da adres takılmaz.
    /// </summary>
    private void MisplacedNumberRules()
    {
        Expression<Func<EmployeeCard, string?>>[] openTexts =
        [
            x => x.FirstName, x => x.LastName, x => x.Phone, x => x.Email, x => x.Address,
            x => x.EmergencyContactName, x => x.EmergencyContactPhone, x => x.JobTitle, x => x.Department,
            x => x.BankName, x => x.BankBranch,
        ];
        foreach (var text in openTexts)
        {
            RuleFor(text)
                .Must(value => value is null || !IdentityNumbers.AppearsIn(value))
                .WithMessage("Buraya TC kimlik numarası ya da IBAN yazılmış. Kendi alanına yazın.");
        }
    }

    private void IdentityRules(TimeProvider clock)
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100).MustBeReadable().WithName("Ad");
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100).MustBeReadable().WithName("Soyad");
        RuleFor(x => x.NationalId)
            .Must(id => id is null || IdentityNumbers.IsNationalId(id))
            .WithMessage("TC kimlik numarası geçersiz. 11 haneyi kontrol edin.");
        RuleFor(x => x.BirthDate)
            .Must(date => date is null || (date >= Earliest && date < clock.TodayInTurkey()))
            .WithMessage("Doğum tarihi geçersiz.");
        RuleFor(x => x.Gender).IsInEnum().WithMessage("Cinsiyet geçersiz.");
        RuleFor(x => x.EducationLevel).IsInEnum().WithMessage("Öğrenim durumu geçersiz.");
        RuleFor(x => x.InsuranceNumber)
            .Matches("^[0-9./-]{1,20}$").WithMessage("SGK sicil numarası yalnız rakamlardan oluşmalı ve en çok 20 karakter olmalı.");
    }

    private void BankRules()
    {
        RuleFor(x => x.Iban)
            .Must(iban => iban is null || IdentityNumbers.IsTurkishIban(iban))
            .WithMessage("IBAN geçersiz. TR ile başlayan 26 karakteri kontrol edin.");
        RuleFor(x => x.BankName).MaximumLength(100).MustBeReadable().WithName("Banka");
        RuleFor(x => x.BankBranch).MaximumLength(100).MustBeReadable().WithName("Banka şubesi");
        RuleFor(x => x.BankAccountNumber)
            .Matches("^[0-9][0-9./-]{0,33}$").WithMessage("Hesap numarası rakamla başlamalı, harf içermemeli ve en çok 34 karakter olmalı.")
            .Must(number => number is null || !IdentityNumbers.IsTurkishIban($"TR{number}"))
            .WithMessage("Buraya IBAN yazılmış. Kendi alanına yazın.");
    }

    private void ContactRules()
    {
        RuleFor(x => x.Phone).Must(IsPhone).WithMessage(PhoneMessage);
        RuleFor(x => x.Email)
            .EmailAddress().WithMessage("E-posta adresi geçersiz.")
            .MaximumLength(256).MustBeReadable().WithName("E-posta");
        RuleFor(x => x.Address).MaximumLength(500).MustBeReadable().WithName("Adres");
        RuleFor(x => x.EmergencyContactName).MaximumLength(200).MustBeReadable().WithName("Acil durumda aranacak kişi");
        RuleFor(x => x.EmergencyContactPhone).Must(IsPhone).WithMessage(PhoneMessage);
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
        RuleFor(x => x.TerminationReason)
            .MustBeTerminationReason()
            .Must((card, code) => code is null || card.TerminationDate is not null)
            .WithMessage("Ayrılış nedeni yalnız işten ayrılış tarihiyle birlikte yazılır.");
        RuleFor(x => x.JobTitle).MaximumLength(150).MustBeReadable().WithName("Görev");
        RuleFor(x => x.Department).MaximumLength(150).MustBeReadable().WithName("Bölüm");
        RuleFor(x => x.OccupationCode)
            .Matches(@"^[0-9]{4}\.[0-9]{2}$").WithMessage("SGK meslek kodu 2411.05 biçiminde yazılmalı.");
        RuleFor(x => x.ContractType).IsInEnum().WithMessage("Sözleşme türü geçersiz.");
        RuleFor(x => x.WorkType).IsInEnum().WithMessage("Çalışma şekli geçersiz.");
    }
}

internal static class TerminationReasonRules
{
    public static IRuleBuilderOptions<T, string?> MustBeTerminationReason<T>(this IRuleBuilder<T, string?> rule) => rule
        .Must(code => code is null || TerminationReasons.Contains(code))
        .WithMessage("Ayrılış nedeni SGK'nın listesinden seçilmeli.");
}
