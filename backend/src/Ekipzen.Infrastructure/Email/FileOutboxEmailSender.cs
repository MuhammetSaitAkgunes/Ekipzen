using System.Text.Encodings.Web;
using System.Text.Json;
using Ekipzen.Application.Common.Email;
using Microsoft.Extensions.Configuration;

namespace Ekipzen.Infrastructure.Email;

/// <summary>Geliştirme ve testte e-postayı klasöre yazar. Üretim yapılandırması bunu kabul etmez.</summary>
public sealed class FileOutboxEmailSender(IConfiguration configuration) : IEmailSender
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _folder = Path.GetFullPath(
        configuration["Email:OutboxPath"]
        ?? throw new InvalidOperationException("Email:OutboxPath tanımlı değil."));

    /// <remarks>Dosya ancak bütünüyle yazılınca <c>.json</c> adını alır; klasörü okuyan yarım ileti görmez.</remarks>
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_folder);
        var file = Path.Combine(_folder, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.json");
        var unfinished = file + ".yaziliyor";
        await File.WriteAllTextAsync(unfinished, JsonSerializer.Serialize(message, Json), cancellationToken);
        File.Move(unfinished, file);
    }
}
