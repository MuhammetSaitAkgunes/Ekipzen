using System.Text;
using Ekipzen.Application.Common;
using Ekipzen.Domain.Documents;

namespace Ekipzen.Application.Features.Reminders;

/// <summary>
/// Firmaya giden hatırlatmanın metni. E-posta ve WhatsApp buradan çıkar; WhatsApp'ınki sığmazsa sığdığı kadar kişiyle kısalır.
/// </summary>
/// <remarks>
/// Ekipzen'den şifresiz çıkan tek kişisel bilgi budur: çalışanın adı ve belgenin adı. TC, ücret, izin ve sağlığı anlatan
/// belgenin adı yazılmaz (<see cref="DocumentCatalog.RevealsHealth"/>).
/// </remarks>
public sealed class ReminderText
{
    /// <summary>
    /// WhatsApp metni bağlantının adresinde gider. Windows'ta tarayıcı, masaüstü uygulamasına yaklaşık 2000 karakterden uzun
    /// adresi vermez; kalan pay WhatsApp'ın kendi eklediklerine. Türkçe harf adreste altı karakter tutar.
    /// </summary>
    public const int MaximumLinkLength = 1900;

    private const int MonthsInShortText = 6;
    private const int NameInShortText = 60;
    private const string HiddenName = "adı burada yazılmayan bir belge";

    private readonly PendingWork _work;
    private readonly Heading _heading;
    private readonly List<Line> _lines;

    public ReminderText(PendingWork work, string companyName, string senderName, string address)
    {
        _work = work;
        _heading = new Heading(OneLine(companyName), OneLine(senderName), address);
        _lines =
        [
            .. LinesOf("Süresi dolan belgeler:", work.Expired),
            .. LinesOf("Eksik belgeler:", work.Missing),
        ];
        Full = Compose(_heading, MonthsOf(int.MaxValue), _lines, omission: null);
    }

    /// <summary>Kısaltılmamış metin.</summary>
    public string Full { get; }

    /// <summary>Metni yazılı WhatsApp bağlantısı ve sığmadığı için içinde olmayan belge sayısı.</summary>
    /// <param name="number">Ülke koduyla, yalnız rakam.</param>
    /// <param name="hasEmail">Kısalan metin, tam listenin e-postada olduğunu söyleyebilir mi?</param>
    public (string Link, int Omitted) ToWhatsApp(string number, bool hasEmail)
    {
        var full = LinkOf(number, Full);
        if (full.Length <= MaximumLinkLength)
        {
            return (full, 0);
        }

        var heading = _heading with { Company = Shorten(_heading.Company), Sender = Shorten(_heading.Sender) };
        var months = MonthsOf(MonthsInShortText);
        var documents = _lines.Sum(line => line.Count);
        var kept = new List<Line>();
        foreach (var line in _lines.Select(line => line with { People = [.. line.People.Select(Shorten)] }))
        {
            Keep(line.People.Count, count => line with { People = line.People.Take(count).ToList() });
        }

        // Hiçbir kişi bütün belgeleriyle sığmadıysa ilk kişinin sığan belgeleri yazılır.
        if (kept.Count == 0 && _lines.Count > 0)
        {
            var first = _lines[0] with { People = [Shorten(_lines[0].People[0])] };
            Keep(first.Documents.Count, count => first with { Documents = first.Documents.Take(count).ToList() });
        }

        return Attempt(kept);

        // Parça büyüdükçe adres uzar; sığan en büyüğü ikiye bölerek bulunur. Hiçbiri sığmazsa satır atlanır.
        void Keep(int most, Func<int, Line> part)
        {
            var (fits, tooMany) = (0, most + 1);
            while (tooMany - fits > 1)
            {
                var middle = (fits + tooMany) / 2;
                (fits, tooMany) = Attempt([.. kept, part(middle)]).Link.Length <= MaximumLinkLength ? (middle, tooMany) : (fits, middle);
            }

            if (fits > 0)
            {
                kept.Add(part(fits));
            }
        }

        (string Link, int Omitted) Attempt(List<Line> lines)
        {
            var omitted = documents - lines.Sum(line => line.Count);
            return (LinkOf(number, Compose(heading, months, lines, OmissionOf(omitted, hasEmail))), omitted);
        }
    }

    public override string ToString() => nameof(ReminderText);

    private static string LinkOf(string number, string text) => $"https://wa.me/{number}?text={Uri.EscapeDataString(text)}";

    private static string? OmissionOf(int documents, bool hasEmail) => documents == 0
        ? null
        : $"ve {documents} belge daha. Tam liste {(hasEmail ? "e-postada ve Ekipzen'de" : "Ekipzen'de")}.";

    private static string Compose(Heading heading, string? months, IEnumerable<Line> lines, string? omission)
    {
        var text = new StringBuilder($"Merhaba,\n\n{heading.Company} için Ekipzen'de tamamlanması beklenenler:\n");
        if (months is not null)
        {
            text.Append($"\nKapatılacak ay: {months}\n");
        }

        foreach (var section in lines.GroupBy(line => line.Section))
        {
            text.Append($"\n{section.Key}\n").AppendJoin('\n', section.Select(line => line.Text)).Append('\n');
        }

        if (omission is not null)
        {
            text.Append($"\n{omission}\n");
        }

        return text.Append($"\nTamamlamak için giriş yapın:\n{heading.Address}\n\n{heading.Sender}\nMali müşaviriniz\n").ToString();
    }

    private string? MonthsOf(int most)
    {
        if (_work.Months.Count == 0)
        {
            return null;
        }

        var names = _work.Months.Take(most).Select(m =>
            m.Month.ToString("MMMM yyyy", TurkishText.Culture) + (m.IsReopened ? " (yeniden açıldı)" : string.Empty));
        var rest = _work.Months.Count - most;
        return string.Join(", ", names) + (rest > 0 ? $" ve {rest} ay daha" : string.Empty);
    }

    /// <summary>Aynı belgeleri beklenen kişiler tek satırdadır; her satırdaki belge herkes için yazılır.</summary>
    private static IEnumerable<Line> LinesOf(string section, IEnumerable<PendingDocument> documents) => documents
        .GroupBy(d => (d.EmployeeId, d.EmployeeName))
        .Select(person => (Name: OneLine(person.Key.EmployeeName), Documents: person.Select(NameOf).ToList()))
        .GroupBy(person => string.Join('\n', person.Documents))
        .Select(people => new Line(section, [.. people.Select(p => p.Name)], people.First().Documents));

    private static string NameOf(PendingDocument document)
    {
        var name = DocumentCatalog.RevealsHealth(document.TypeCode)
            ? HiddenName
            : DocumentCatalog.Find(document.TypeCode)?.Name ?? HiddenName;
        return document.ExpiresOn is { } day ? $"{name} (son tarihi {day.ToString("d.MM.yyyy", TurkishText.Culture)})" : name;
    }

    private static string OneLine(string name) => InputText.Clean(name) ?? string.Empty;

    private static string Shorten(string name)
    {
        if (name.Length <= NameInShortText)
        {
            return name;
        }

        // Emoji iki karakter tutar, ortasından kesilmez.
        var end = char.IsHighSurrogate(name[NameInShortText - 1]) ? NameInShortText - 1 : NameInShortText;
        return name[..end].TrimEnd() + "…";
    }

    private sealed record Heading(string Company, string Sender, string Address);

    /// <summary>Bir satır: kişilerin her birinden belgelerin hepsi beklenir.</summary>
    private sealed record Line(string Section, IReadOnlyList<string> People, IReadOnlyList<string> Documents)
    {
        public string Text => $"- {string.Join(", ", People)}: {string.Join(", ", Documents)}";

        public int Count => People.Count * Documents.Count;
    }
}
