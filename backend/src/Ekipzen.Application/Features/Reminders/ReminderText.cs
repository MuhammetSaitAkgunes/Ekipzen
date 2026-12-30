using System.Text;
using Ekipzen.Application.Common;
using Ekipzen.Domain.Documents;

namespace Ekipzen.Application.Features.Reminders;

/// <summary>
/// Firmaya giden hatırlatmanın metni, elle de gönderilse kendiliğinden de gitse. E-posta ve WhatsApp buradan çıkar; WhatsApp'ınki
/// sığmazsa sığdığı kadar kişiyle kısalır.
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

    public ReminderText(PendingWork work, string companyName, ReminderSignature signature, string address)
    {
        _work = work;
        _heading = new Heading(OneLine(companyName), signature with { Advisors = [.. signature.Advisors.Select(OneLine)] }, address);
        _lines =
        [
            .. LinesOf("Süresi dolan belgeler:", work.Expired),
            .. LinesOf("Süresi yaklaşan belgeler:", work.Approaching),
            .. LinesOf("Eksik belgeler:", work.Missing),
        ];
        Full = Compose(_heading, MonthsOf(int.MaxValue), _lines, omission: null);
    }

    /// <summary>Kısaltılmamış metin.</summary>
    public string Full { get; }

    public static string SubjectOf(string companyName) => $"{OneLine(companyName)}: Ekipzen'de bekleyen işler";

    /// <param name="number">Ülke koduyla, yalnız rakam.</param>
    public WhatsAppMessage ToWhatsApp(string number)
    {
        var full = new WhatsAppMessage(number, Full, Omitted: 0);
        if (full.Link.Length <= MaximumLinkLength)
        {
            return full;
        }

        var signature = _heading.Signature with { Advisors = [.. _heading.Signature.Advisors.Select(Shorten)] };
        var heading = _heading with { Company = Shorten(_heading.Company), Signature = signature };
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

        WhatsAppMessage Attempt(List<Line> lines)
        {
            var omitted = documents - lines.Sum(line => line.Count);
            var omission = omitted == 0 ? null : $"ve {omitted} belge daha. Tam liste Ekipzen'de.";
            return new WhatsAppMessage(number, Compose(heading, months, lines, omission), omitted);
        }
    }

    public override string ToString() => nameof(ReminderText);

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

        return text.Append($"\nTamamlamak için giriş yapın:\n{heading.Address}\n\n{heading.Signature.Text}").ToString();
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

    private sealed record Heading(string Company, ReminderSignature Signature, string Address);

    /// <summary>Bir satır: kişilerin her birinden belgelerin hepsi beklenir.</summary>
    private sealed record Line(string Section, IReadOnlyList<string> People, IReadOnlyList<string> Documents)
    {
        public string Text => $"- {string.Join(", ", People)}: {string.Join(", ", Documents)}";

        public int Count => People.Count * Documents.Count;
    }
}

/// <summary>İletinin altındaki imza.</summary>
/// <param name="Advisors">Elle gönderilende gönderen; kendiliğinden gidende firmanın bütün müşavirleri.</param>
/// <param name="IsAutomatic">Kendiliğinden giden ileti müşavirin ağzından yazılmaz: onu o an gönderen bir kişi yoktur.</param>
public sealed record ReminderSignature(IReadOnlyList<string> Advisors, bool IsAutomatic)
{
    public string Text => (IsAutomatic, Advisors.Count) switch
    {
        (false, _) => $"{Advisors[0]}\nMali müşaviriniz\n",
        (true, 0) => Automatic,
        (true, _) => $"{Automatic}Hangi hatırlatmaların gideceğini mali müşaviriniz seçer: {string.Join(", ", Advisors)}\n",
    };

    private const string Automatic = "Bu hatırlatmayı Ekipzen kendiliğinden gönderdi.\n";

    public override string ToString() => nameof(ReminderSignature);
}

/// <summary>WhatsApp'a bağlantıyla giden metin.</summary>
/// <param name="Omitted">Sığmadığı için metinde olmayan belge sayısı.</param>
public sealed record WhatsAppMessage(string Number, string Text, int Omitted)
{
    public string Link { get; } = $"https://wa.me/{Number}?text={Uri.EscapeDataString(Text)}";

    public override string ToString() => nameof(WhatsAppMessage);
}
