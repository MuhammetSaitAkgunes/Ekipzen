using System.Text.RegularExpressions;
using Ekipzen.Application.Common;

namespace Ekipzen.Application.Features.Personnel.Import;

/// <summary>
/// Sütun başlığını tanır. Müşavirlerin dosyaları birbirinden farklıdır; tanınmayan sütunu kişi ekranda
/// seçer. Yeni bir yazım görülünce yalnız buradaki listeye eklenir.
/// </summary>
public static partial class ColumnMatcher
{
    private static readonly Dictionary<string, ImportField> Known = Index(
        (ImportField.FirstName, ["Ad", "Adı", "İsim", "İsmi", "Personel Adı", "Çalışan Adı", "Sigortalı Adı"]),
        (ImportField.LastName, ["Soyad", "Soyadı", "Soy İsim", "Soyismi", "Personel Soyadı", "Çalışan Soyadı", "Sigortalı Soyadı"]),
        (ImportField.FullName, ["Ad Soyad", "Adı Soyadı", "Ad ve Soyad", "Adı ve Soyadı", "İsim Soyisim", "Personel", "Personel Ad Soyad",
            "Personel Adı Soyadı", "Personelin Adı Soyadı", "Çalışan", "Çalışan Adı Soyadı", "Çalışanın Adı Soyadı", "Sigortalı Adı Soyadı",
            "Sigortalının Adı Soyadı"]),
        (ImportField.NationalId, ["TC", "TC No", "TC Kimlik", "TC Kimlik No", "TC Kimlik Numarası", "TCKN", "TC No Kimlik", "Kimlik No",
            "Kimlik Numarası", "Vatandaşlık No", "TC Vatandaşlık No", "SGK Sicil TC", "Sigortalı TC", "Sigortalı TC Kimlik No"]),
        (ImportField.BirthDate, ["Doğum Tarihi", "Doğum Tar", "D. Tarihi", "Doğum Günü"]),
        (ImportField.Gender, ["Cinsiyet", "Cinsiyeti"]),
        (ImportField.EducationLevel, ["Öğrenim", "Öğrenim Durumu", "Eğitim", "Eğitim Durumu", "Öğrenim Düzeyi", "Eğitim Seviyesi", "Tahsil", "Tahsili", "Mezuniyet"]),
        (ImportField.Phone, ["Telefon", "Telefon No", "Telefon Numarası", "Tel", "Tel No", "Cep", "Cep Tel", "Cep No", "Cep Telefonu", "GSM", "GSM No", "Mobil"]),
        (ImportField.Email, ["E-posta", "E-posta Adresi", "E-mail", "E-mail Adresi", "Mail", "Mail Adresi", "Kişisel E-posta", "Elektronik Posta"]),
        (ImportField.Address, ["Adres", "Adresi", "Ev Adresi", "İkamet Adresi", "İkametgah", "İkametgah Adresi"]),
        (ImportField.EmergencyContactName, ["Acil Durumda Aranacak Kişi", "Acil Durum Kişisi", "Acil Durum Kişi", "Acil Durum Yakını", "Yakını", "Yakınının Adı"]),
        (ImportField.EmergencyContactPhone, ["Acil Durum Telefonu", "Acil Durum Telefon", "Acil Durum Tel", "Acil Durumda Aranacak Telefon",
            "Acil Durumda Aranacak Kişi Telefonu", "Acil Telefon", "Yakınının Telefonu", "Yakını Telefon"]),
        (ImportField.HireDate, ["İşe Giriş", "İşe Giriş Tarihi", "İşe Giriş Tar", "Giriş Tarihi", "İşe Başlama", "İşe Başlama Tarihi",
            "Başlama Tarihi", "Başlangıç Tarihi", "SGK Giriş", "SGK Giriş Tarihi"]),
        (ImportField.TerminationDate, ["İşten Ayrılış", "İşten Ayrılış Tarihi", "Ayrılış Tarihi", "Ayrılma Tarihi", "İşten Çıkış",
            "İşten Çıkış Tarihi", "Çıkış", "Çıkış Tarihi", "SGK Çıkış Tarihi"]),
        (ImportField.TerminationReason, ["Ayrılış Nedeni", "İşten Ayrılış Nedeni", "SGK Ayrılış Nedeni", "Ayrılış Kodu", "Çıkış Nedeni",
            "İşten Çıkış Nedeni", "SGK Çıkış Nedeni", "SSK Çıkış Nedeni", "Çıkış Kodu", "İşten Çıkış Kodu", "SGK Çıkış Kodu"]),
        (ImportField.JobTitle, ["Görev", "Görevi", "Unvan", "Unvanı", "Pozisyon", "Meslek", "Mesleği", "Meslek Adı"]),
        (ImportField.Department, ["Bölüm", "Bölümü", "Departman", "Departmanı", "Birim", "Birimi", "Kısım"]),
        (ImportField.OccupationCode, ["Meslek Kodu", "SGK Meslek Kodu", "SGK Meslek", "ISCO Kodu"]),
        (ImportField.ContractType, ["Sözleşme", "Sözleşme Türü", "Sözleşme Tipi", "İş Sözleşmesi", "İş Sözleşmesi Türü"]),
        (ImportField.WorkType, ["Çalışma Şekli", "Çalışma Türü", "Çalışma Tipi", "Çalışma Biçimi"]),
        (ImportField.Iban, ["IBAN", "IBAN No", "IBAN Numarası", "Banka IBAN", "Maaş IBAN", "Hesap IBAN"]),
        (ImportField.BankName, ["Banka", "Banka Adı", "Bankası", "Bankanın Adı"]),
        (ImportField.BankBranch, ["Banka Şubesi", "Banka Şube", "Banka Şube Kodu", "Şube Kodu"]),
        (ImportField.BankAccountNumber, ["Banka Hesabı", "Banka Hesap No", "Banka Hesap Numarası", "Hesap No", "Hesap Numarası", "Maaş Hesabı"]),
        (ImportField.InsuranceNumber, ["SGK Sicil No", "SSK Sicil No", "SGK Sicil Numarası", "SSK Sicil Numarası", "Sigorta Sicil No", "SGK No", "SSK No"]),
        (ImportField.Insurance, ["Sigortalılık", "Sigortalılık Durumu", "Sigorta Durumu", "Sigorta Türü"]),
        (ImportField.Incentive, ["Kanun No", "Kanun Numarası", "SGK Kanun No", "Teşvik", "Teşvik Kanun No", "Teşvik Kanun Numarası", "Teşvik Kodu"]),
        (ImportField.Disability, ["Engellilik", "Engellilik Derecesi", "Engelli Derecesi", "Engellilik Durumu", "Engel Durumu", "Engel Derecesi",
            "Sakatlık Durumu", "Sakatlık Derecesi"]),
        (ImportField.AppliesMinimumWageExemption, ["Asgari Ücret İstisnası", "Asgari Ücret Vergi İstisnası"]),
        (ImportField.Wage, ["Ücret", "Ücreti", "Ücret Tutarı", "Aylık Ücret", "Aylık Ücreti", "Maaş", "Maaşı", "Aylık Maaş"]),
        (ImportField.WageBasis, ["N/B", "Net/Brüt", "Net mi Brüt mü", "Net ya da Brüt"]),
        (ImportField.WageKind, ["Nevi", "Ücret Nevi", "Ücret Türü", "Ücret Şekli", "Ücret Tipi"]),
        (ImportField.IsMinimumWage, ["Asgari Ücretli", "Asgari Ücretli mi", "Asgari Ücret mi"]));

    /// <summary>Başlığın karşılığı, tanınmıyorsa <c>null</c>. "(gg.aa.yyyy)" ya da "*" gibi ekler önemsizdir.</summary>
    public static ImportField? Match(string? header) =>
        Known.TryGetValue(TurkishText.Key(Notes().Replace(header ?? string.Empty, string.Empty)), out var field) ? field : null;

    /// <summary>
    /// Yan yana duran başlıkların eşlenmesi. Bir alan yalnız bir sütundan gelir, ilk uyan sütun alır. Ad ve
    /// soyad hem ayrı hem birlikte varsa ayrı olanlar seçilir.
    /// </summary>
    public static IReadOnlyList<ImportField?> MatchAll(IEnumerable<string?> headers)
    {
        var fields = headers.Select(Match).ToList();
        var separate = fields.Contains(ImportField.FirstName) && fields.Contains(ImportField.LastName);
        var seen = new HashSet<ImportField>();

        return fields.ConvertAll(field => field is { } f && IsWanted(f) && seen.Add(f) ? field : null);

        bool IsWanted(ImportField field) => field switch
        {
            ImportField.FullName => !separate,
            ImportField.FirstName or ImportField.LastName => separate || !fields.Contains(ImportField.FullName),
            _ => true,
        };
    }

    private static Dictionary<string, ImportField> Index(params (ImportField Field, string[] Headers)[] known) =>
        known.SelectMany(k => k.Headers.Select(header => (Key: TurkishText.Key(header), k.Field)))
            .ToDictionary(k => k.Key, k => k.Field);

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Notes();
}
