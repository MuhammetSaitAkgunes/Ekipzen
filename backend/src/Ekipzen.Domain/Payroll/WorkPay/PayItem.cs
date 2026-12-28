using Ekipzen.Domain.Payroll.Statutory;

namespace Ekipzen.Domain.Payroll.WorkPay;

/// <summary>Firmanın ya da kişinin kendi değerini yazabildiği hesap kalemi. Adı veritabanında durur, değişmez.</summary>
public enum PayItem
{
    /// <summary>Haftalık 45 saati aşan çalışmanın bir saati, saat ücretinin katı olarak.</summary>
    Overtime,

    /// <summary>45 saatten kısa haftanın 45 saate kadarki fazla süreli çalışmasının bir saati, saat ücretinin katı olarak.</summary>
    ExtraHours,

    /// <summary>Hafta tatilinde çalışılan gün, günlük ücretin katı olarak. Aylık ücretin içindeki tatil gününe eklenir.</summary>
    RestDayWork,

    /// <summary>Resmî tatilde çalışılan gün, günlük ücretin katı olarak. Aylık ücretin içindeki tatil gününe eklenir.</summary>
    HolidayWork,

    /// <summary>Saat ücretini bulmak için aylık ücretin bölündüğü saat.</summary>
    MonthlyHours,

    /// <summary>Yemek günü başına ödenen tutar. Kanunda karşılığı yoktur; yazılmazsa hesaba girmez.</summary>
    DailyMeal,
}

/// <summary>Kalemin değerinin ne olduğu ve tutarın neyle çarpıldığı.</summary>
public enum PayUnit
{
    HourlyWage,
    DailyWage,
    Hours,
    Money,
}

/// <summary>Sözleşmenin kanundan hangi yöne ayrılabileceği: yalnız çalışanın lehine.</summary>
public enum LegalLimit
{
    None,
    AtLeast,
    AtMost,
}

/// <summary>Kanundaki değer ve geçerli olduğu ilk ay. Değer değişince eski satır durur, yenisi eklenir.</summary>
public sealed record PayLaw(DateOnly From, decimal Value, IReadOnlyList<StatutorySource> Sources);

/// <param name="Item">Kalem.</param>
/// <param name="Name">Hata mesajında görünen ad.</param>
/// <param name="Unit">Değerin birimi.</param>
/// <param name="Limit">Kanundaki değerin hangi yönde sınır olduğu.</param>
/// <param name="Smallest">Yazılabilen en küçük değer.</param>
/// <param name="Largest">Yazılabilen en büyük değer; 1,5 yerine 15 yazılmasını yakalar.</param>
/// <param name="Law">Kanundaki değerler, eskiden yeniye; kanunda yoksa boş.</param>
public sealed record PayItemDefinition(
    PayItem Item, string Name, PayUnit Unit, LegalLimit Limit, decimal Smallest, decimal Largest, IReadOnlyList<PayLaw> Law)
{
    public PayLaw? LawOn(DateOnly month) => Law.LastOrDefault(law => law.From <= month);

    /// <summary>Değer, o ay ya da sonrasında geçerli bilinen bir kanun değerinin gerisinde kalıyorsa o satır.</summary>
    public PayLaw? BrokenLaw(decimal value, DateOnly month) =>
        Law.Where(law => law == LawOn(month) || law.From > month).FirstOrDefault(law => FallsShort(value, law));

    /// <summary>Değer, o ayın kanununa göre çalışanın hakkını düşürüyor mu?</summary>
    public bool FallsShort(decimal value, DateOnly month) => LawOn(month) is { } law && FallsShort(value, law);

    private bool FallsShort(decimal value, PayLaw law) => Limit switch
    {
        LegalLimit.AtLeast => value < law.Value,
        LegalLimit.AtMost => value > law.Value,
        _ => false,
    };
}
