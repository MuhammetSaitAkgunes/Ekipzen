using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Leave;
using Ekipzen.Domain.Timesheets;
using Ekipzen.Infrastructure.Personnel;
using Microsoft.Extensions.Logging;

namespace Ekipzen.Infrastructure.Closing;

/// <summary>Donmuş kaydın metne çevrildiği, şifrelendiği ve açıldığı tek yer.</summary>
public sealed class ClosedRecordMapper(PersonalDataProtector protector, ILogger<ClosedRecordMapper> logger)
{
    private const string Record = "Closing.Record";
    private const string Reason = "Closing.ReopenReason";

    /// <summary>İzin türü ve eksik gün nedeni koduyla yazılır: kod değişmez, ad değişebilir.</summary>
    private static readonly JsonSerializerOptions Format = new()
    {
        IgnoreReadOnlyProperties = true,
        Converters =
        {
            new JsonStringEnumConverter(),
            new CodeConverter<LeaveType>(LeaveCatalog.Find, type => type.Code),
            new CodeConverter<MissingReason>(MissingReasonCatalog.FindAny, reason => reason.Code),
        },
    };

    public static string Serialize(ClosedPerson person) => JsonSerializer.Serialize(person, Format);

    public static ClosedPerson Deserialize(string text) =>
        JsonSerializer.Deserialize<ClosedPerson>(text, Format) ?? throw new JsonException("Donmuş kayıt boş.");

    public string Protect(string serialized) => protector.Protect(serialized, Record)!;

    public string ProtectReason(string reason) => protector.Protect(reason, Reason)!;

    /// <param name="row">Donmuş satır.</param>
    /// <param name="month">Satırın kapanışındaki ay. Kayıt başka bir kişiye ya da aya aitse açılmamış sayılır.</param>
    /// <exception cref="ConflictException">Kayıt açılamıyor; yerine canlı hesap gösterilmez, donmuş sanılırdı.</exception>
    public ClosedPerson Read(ClosedEmployee row, TimesheetMonth month)
    {
        try
        {
            var person = Deserialize(protector.Unprotect(row.RecordProtected, Record)!);
            if (person.Employments.All(e => e.EmployeeId == row.EmployeeId && e.Month == month.First))
            {
                return person;
            }

            logger.LogError("{ClosedEmployeeId} numaralı donmuş kayıt başka bir kişiye ya da aya ait.", row.Id);
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            // Çözümleme hatasının metni kaydın içinden parça taşıyabilir; yalnız türü yazılır.
            logger.LogError("{ClosedEmployeeId} numaralı donmuş kayıt açılamadı: {Failure}.", row.Id, ex.GetType().Name);
        }

        throw new ConflictException(
            "Kapatılan ayın kaydı açılamadı, sayılar gösterilemiyor. Bize haber verin.", ErrorCodes.ClosedMonthUnreadable);
    }

    public string? ReadReason(MonthClosing closing)
    {
        try
        {
            return protector.Unprotect(closing.ReopenReasonProtected, Reason);
        }
        catch (CryptographicException ex)
        {
            logger.LogError(ex, "{MonthClosingId} numaralı kapanışın geri açma gerekçesi açılamadı.", closing.Id);
            return "Gerekçe açılamadı.";
        }
    }

    private sealed class CodeConverter<T>(Func<string, T?> find, Func<T, string> codeOf) : JsonConverter<T>
        where T : class
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            find(reader.GetString()!) ?? throw new JsonException($"{typeof(T).Name} listesinde olmayan bir kod.");

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            writer.WriteStringValue(codeOf(value));
    }
}
