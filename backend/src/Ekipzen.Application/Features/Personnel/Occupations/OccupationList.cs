using System.Text;
using System.Text.RegularExpressions;
using Ekipzen.Application.Common;
using Ekipzen.Domain.Common;

namespace Ekipzen.Application.Features.Personnel.Occupations;

/// <summary>SGK meslek kodları ve içinde arama. Liste <c>meslekler.tsv</c> dosyasındadır; kaynağı ve okunduğu gün de orada yazar.</summary>
/// <remarks>Kartın kodu bu listeyle denetlenmez: SGK listeye kod ekler, eldeki dosya geride kalabilir.</remarks>
public sealed partial class OccupationList
{
    public const int PageSize = 50;

    private readonly IReadOnlyList<Entry> _entries;

    private readonly Dictionary<string, NamedCode> _byCode;

    private OccupationList(IReadOnlyList<Entry> entries) =>
        (_entries, _byCode) = (entries, entries.ToDictionary(entry => entry.Occupation.Code, entry => entry.Occupation));

    public static OccupationList ReadOfficial()
    {
        using var file = typeof(OccupationList).Assembly.GetManifestResourceStream(typeof(OccupationList), "meslekler.tsv")!;
        using var reader = new StreamReader(file, Encoding.UTF8);
        return Read(reader);
    }

    /// <exception cref="FormatException">Satır "kod, sekme, ad" değil ya da kod ikinci kez geçiyor.</exception>
    public static OccupationList Read(TextReader reader)
    {
        var entries = new Dictionary<string, Entry>();
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith('#'))
            {
                continue;
            }

            var row = Row().Match(line);
            if (!row.Success || !entries.TryAdd(row.Groups["code"].Value, Entry.Of(row.Groups["code"].Value, row.Groups["name"].Value)))
            {
                throw new FormatException($"Meslek listesinin satırı okunamadı ya da kodu ikinci kez geçiyor: {line}");
            }
        }

        return new OccupationList([.. entries.Values]);
    }

    /// <returns>Listede yoksa <c>null</c>.</returns>
    public NamedCode? Find(string code) => _byCode.GetValueOrDefault(code);

    /// <summary>
    /// Her kelimesi adda ya da kodda geçen meslekler; kelimelerin sırası ve Türkçe harfler fark etmez. Aranan bir
    /// kelimeyle başlayanlar, onu ortasında taşıyanlardan önce gelir.
    /// </summary>
    public OccupationMatches Search(string? text)
    {
        var words = TurkishText.Words(text);
        var found = _entries.Where(entry => words.All(entry.Contains)).ToList();
        return new OccupationMatches(
            [.. found.OrderByDescending(entry => words.Count(entry.HasWordStartingWith)).Take(PageSize).Select(entry => entry.Occupation)],
            found.Count);
    }

    [GeneratedRegex(@"^(?<code>[0-9]{4}\.[0-9]{2})\t(?<name>\S.*)$")]
    private static partial Regex Row();

    /// <param name="Text">Aranan kelimeler; her birinin önünde boşluk vardır.</param>
    private sealed record Entry(NamedCode Occupation, string Text)
    {
        /// <remarks>SGK'nın ekranları kodu noktasız altı hane olarak da ister.</remarks>
        public static Entry Of(string code, string name) =>
            new(new NamedCode(code, name), string.Concat(TurkishText.Words($"{code} {code.Replace(".", "")} {name}").Select(word => $" {word}")));

        public bool Contains(string word) => Text.Contains(word, StringComparison.Ordinal);

        public bool HasWordStartingWith(string word) => Text.Contains($" {word}", StringComparison.Ordinal);
    }
}

/// <param name="Items">En çok <see cref="OccupationList.PageSize"/> meslek.</param>
/// <param name="Total">Aramaya uyan bütün mesleklerin sayısı.</param>
public sealed record OccupationMatches(IReadOnlyList<NamedCode> Items, int Total);
