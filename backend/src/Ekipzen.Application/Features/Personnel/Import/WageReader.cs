using Ekipzen.Application.Common;
using Ekipzen.Application.Features.Pay;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Statutory;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Domain.Personnel;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Application.Features.Personnel.Import;

public enum WageKind
{
    Monthly,
    Daily,
    Hourly,
}

/// <summary>Satırın ücreti; yazılamıyorsa yalnız nedeni.</summary>
/// <param name="From">Kişinin seçtiği ilk ay; işe girişten önceyse kayıt girişten başlar.</param>
/// <param name="Terms">Yazılacak ücret.</param>
/// <param name="Notice">Ücretin neden yazılamadığı ya da neye bakılması gerektiği. Tutarı yinelemez.</param>
public sealed record ImportWage(DateOnly From, WageTerms? Terms, string? Notice = null)
{
    public override string ToString() => nameof(ImportWage);
}

/// <summary>
/// Ücret sütunlarını okur. Buradaki sorun kişinin kaydedilmesini engellemez: ücret sonra kartından yazılabilir. Ekipzen
/// yalnız aylık ücretle hesap yapar; günlük ve saatlik ücret aya çevrilmez.
/// </summary>
/// <param name="columns">Alanın dosyadaki sütunu.</param>
/// <param name="from">Kişinin seçtiği ilk ay; seçmediyse boş.</param>
/// <param name="calendar">Asgari ücret için.</param>
public sealed class WageReader(IReadOnlyDictionary<ImportField, int> columns, DateOnly? from, StatutoryCalendar calendar)
{
    private static readonly Dictionary<string, WageBasis> Bases = CellReader.Choices(
        (WageBasis.Net, ["N", "Net"]), (WageBasis.Gross, ["B", "Brüt"]));

    private static readonly Dictionary<string, WageKind> Kinds = CellReader.Choices(
        (WageKind.Monthly, ["Ay", "Aylık", "Aylık ücret", "Aylıklı"]),
        (WageKind.Daily, ["Gün", "Günlük", "Günlük ücret", "Yevmiye", "Yevmiyeli"]),
        (WageKind.Hourly, ["Saat", "Saatlik", "Saatlik ücret", "Saat ücretli"]));

    private static readonly Dictionary<string, bool> Marks = CellReader.Choices(
        (true, ["Evet", "E", "Var", "X", "1", "Doğru", "True"]), (false, ["Hayır", "H", "Yok", "0", "Yanlış", "False"]));

    /// <summary>Asgari ücretin bundan küçük parçası olan tutar yazılmaz: "33.030", Excel'de 33,03 olmuş olabilir.</summary>
    private const int SmallestShare = 10;

    private const string BelowMinimum =
        "Yazılır, ama o ayın asgari ücretinin altında. Kısmi süreli değilse bordrosu hesaplanmaz.";

    /// <returns>Dosyadan ücret alınmıyorsa ya da ay daha seçilmediyse <c>null</c>.</returns>
    public ImportWage? Read(SheetRow row, EmployeeCard card)
    {
        if (from is not { } month || (!columns.ContainsKey(ImportField.Wage) && !columns.ContainsKey(ImportField.IsMinimumWage)))
        {
            return null;
        }

        var amount = Take(ImportField.Wage, CellReader.Amount);
        var basis = Take(ImportField.WageBasis, cell => CellReader.Choice(cell, Bases, "Net, Brüt"));
        var kind = Take(ImportField.WageKind, cell => CellReader.Choice(cell, Kinds, "Aylık, Günlük, Saatlik"));
        var isMinimum = Take(ImportField.IsMinimumWage, cell =>
            cell.Kind == CellKind.Boolean ? new(cell.IsTrue) : CellReader.Choice(cell, Marks, "Evet, Hayır"));
        if (amount.Value == 0m)
        {
            amount = default;
        }

        (string? Text, bool Applies)[] problems =
        [
            ("Kişi bu aydan önce ayrılmış.", card.TerminationDate < month),
            ($"Tutar: {amount.Problem}", amount.Problem is not null),
            ("Dosyada tutar yok.", amount.Value is null && isMinimum.Value != true),
            ($"Ücret türü: {kind.Problem}", kind.Problem is not null),
            ("Ücret günlük. Ekipzen yalnız aylık ücretle hesap yapar, günlük ücreti aya çevirmez.", kind.Value == WageKind.Daily),
            ("Ücret saatlik. Ekipzen yalnız aylık ücretle hesap yapar, saatlik ücreti aya çevirmez.", kind.Value == WageKind.Hourly),
            ("Ücretin aylık mı, günlük mü, saatlik mi olduğu yazılmamış.", kind.Value is null && columns.ContainsKey(ImportField.WageKind)),
            ($"Net/brüt: {basis.Problem}", basis.Problem is not null),
            ("Ücretin net mi brüt mü olduğu yazılmamış.", basis.Value is null),
            ($"Asgari ücretli: {isMinimum.Problem}", isMinimum.Problem is not null),
        ];
        return problems.FirstOrDefault(problem => problem.Applies).Text is { } text
            ? new ImportWage(month, null, text)
            : Decide(month, amount.Value, basis.Value!.Value, isMinimum.Value == true, card);

        CellReading<T> Take<T>(ImportField field, Func<SheetCell, CellReading<T>> read) =>
            columns.TryGetValue(field, out var column) ? read(row[column]) : default;
    }

    /// <summary>
    /// Asgari ücretlinin boş tutarı ayın asgari ücretidir. Yazılmış tutar onu tutmuyorsa hangisinin doğru olduğu bilinemez:
    /// geçen yılın tutarı kalmış olabilir.
    /// </summary>
    private ImportWage Decide(DateOnly month, decimal? written, WageBasis basis, bool isMinimum, EmployeeCard card)
    {
        var first = month < card.HireDate ? TimesheetMonth.Of(card.HireDate!.Value).First : month;
        var minimum = calendar.Find(first)?.MinimumWage(basis);
        var amount = written ?? minimum;
        (string Text, bool Applies)[] problems =
        [
            ("Asgari ücretli yazıyor, o ayın asgari ücreti Ekipzen'de kayıtlı değil.", amount is null),
            ("Asgari ücretli yazıyor ama tutar o ayın asgari ücretini tutmuyor. Hangisi doğruysa kartından yazın.",
                isMinimum && minimum is not null && amount != minimum),
            ("Tutar o ayın asgari ücretinin onda birinden küçük; Excel sayıyı bozmuş olabilir. Doğruysa kartından yazın.",
                amount * SmallestShare < minimum),
            ("Tutar on milyon liradan küçük olmalı.", amount > SaveWageCommandValidator.MaximumAmount),
        ];
        return problems.FirstOrDefault(problem => problem.Applies).Text is { } text
            ? new ImportWage(month, null, text)
            : new ImportWage(month, new WageTerms(amount!.Value, basis), IsTooLow(amount, minimum, card) ? BelowMinimum : null);
    }

    private static bool IsTooLow(decimal? amount, decimal? minimum, EmployeeCard card) =>
        amount < minimum && card.WorkType != WorkType.PartTime;
}
