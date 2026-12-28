using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Payroll;
using Ekipzen.Domain.Payroll.Payslips;
using Ekipzen.Domain.Payroll.WorkPay;
using Ekipzen.Infrastructure.Personnel;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Payroll;

/// <summary>Bordronun metne çevrildiği, şifrelendiği ve açıldığı tek yer.</summary>
public sealed class PayrollRecordMapper(PersonalDataProtector protector, ILogger<PayrollRecordMapper> logger)
{
    private const string Record = "Payroll.Payslip";
    private const string Reason = "Payroll.WithdrawReason";

    private static readonly JsonSerializerOptions Format = new()
    {
        IgnoreReadOnlyProperties = true,
        Converters = { new JsonStringEnumConverter(), new EarningsConverter(), new RatesConverter() },
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Format);

    public static T Deserialize<T>(string text) =>
        JsonSerializer.Deserialize<T>(text, Format) ?? throw new JsonException("Kayıt boş.");

    public string Protect(Payslip payslip) => protector.Protect(Serialize(payslip), Record)!;

    public string ProtectReason(string reason) => protector.Protect(reason, Reason)!;

    public string Protect(MonthlyPayValues values) => protector.Protect(Serialize(values), FieldOf(MonthlyPayRecordKind.Entry))!;

    public string Protect(IReadOnlyDictionary<StatementLine, decimal> amounts) =>
        protector.Protect(Serialize(amounts.OrderBy(a => a.Key).ToDictionary()), FieldOf(MonthlyPayRecordKind.ExternalStatement))!;

    /// <param name="row">Donmuş satır.</param>
    /// <param name="month">Satırın bordrosundaki ay. Kayıt başka bir kişiye, döneme ya da aya aitse açılmamış sayılır.</param>
    /// <exception cref="ConflictException">Kayıt açılamıyor.</exception>
    public Payslip Read(ApprovedPayslip row, DateOnly month) => Open(nameof(ApprovedPayslip), row.Id, () =>
    {
        var payslip = Deserialize<Payslip>(protector.Unprotect(row.RecordProtected, Record)!);
        return payslip.EmployeeId == row.EmployeeId && payslip.HiredOn == row.HiredOn && payslip.Month == month
            ? payslip
            : throw new JsonException("Kayıt başka bir kişiye ya da aya ait.");
    });

    /// <returns>Kayıt yoksa boş girdi.</returns>
    /// <exception cref="ConflictException">Kayıt açılamıyor; boş sayılsaydı bordro eksik tutarla hesaplanırdı.</exception>
    public MonthlyPayValues ReadEntry(MonthlyPayRecord? row) => Read(row, MonthlyPayRecordKind.Entry, MonthlyPayValues.Empty);

    /// <returns>Kayıt yoksa boş liste.</returns>
    /// <exception cref="ConflictException">Kayıt açılamıyor.</exception>
    public IReadOnlyDictionary<StatementLine, decimal> ReadExternal(MonthlyPayRecord? row) =>
        Read(row, MonthlyPayRecordKind.ExternalStatement, new Dictionary<StatementLine, decimal>());

    public string ReadReason(ApprovedPayroll payroll)
    {
        try
        {
            return protector.Unprotect(payroll.WithdrawReasonProtected, Reason) ?? string.Empty;
        }
        catch (CryptographicException ex)
        {
            logger.LogError(ex, "{ApprovedPayrollId} numaralı bordro onayının geri alma gerekçesi açılamadı.", payroll.Id);
            return "Gerekçe açılamadı.";
        }
    }

    private T Read<T>(MonthlyPayRecord? row, MonthlyPayRecordKind kind, T empty) => row is null
        ? empty
        : Open(nameof(MonthlyPayRecord), row.Id, () => Deserialize<T>(protector.Unprotect(row.ValuesProtected, FieldOf(kind))!));

    private T Open<T>(string table, int id, Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            // Çözümleme hatasının metni kaydın içinden parça taşıyabilir; yalnız türü yazılır.
            logger.LogError("{Table} tablosundaki {RecordId} numaralı kayıt açılamadı: {Failure}.", table, id, ex.GetType().Name);
            throw new ConflictException(
                "Bordronun kayıtlarından biri açılamadı, tutarlar gösterilemiyor. Bize haber verin.", ErrorCodes.PayrollUnreadable);
        }
    }

    private static string FieldOf(MonthlyPayRecordKind kind) => $"Payroll.{kind}";

    /// <summary>Yalnız tutarı olan kalemler, adıyla.</summary>
    private sealed class EarningsConverter : JsonConverter<Earnings>
    {
        public override Earnings Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            Earnings.Of(JsonSerializer.Deserialize<Dictionary<EarningKind, decimal>>(ref reader, options)!);

        public override void Write(Utf8JsonWriter writer, Earnings value, JsonSerializerOptions options) => JsonSerializer.Serialize(
            writer, Enum.GetValues<EarningKind>().Where(kind => value[kind] != 0m).ToDictionary(kind => kind, kind => value[kind]), options);
    }

    private sealed class RatesConverter : JsonConverter<PayRates>
    {
        public override PayRates Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            PayRates.Restore(JsonSerializer.Deserialize<List<AppliedRate>>(ref reader, options)!);

        public override void Write(Utf8JsonWriter writer, PayRates value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value.All, options);
    }
}
