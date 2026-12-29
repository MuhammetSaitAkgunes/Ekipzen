using Ekipzen.Domain.Common;

namespace Ekipzen.Domain.Reminders;

/// <summary>Firmaya hatırlatmaların gittiği WhatsApp numarası. Firma başına en çok bir tanedir.</summary>
public sealed class CompanyContact : ITenantScoped
{
    public int Id { get; private set; }

    public int TenantId { get; private set; }

    /// <summary><see cref="Reminders.WhatsAppNumber.Normalize"/> biçiminde.</summary>
    public required string WhatsAppNumber { get; set; }

    public required DateTime UpdatedAtUtc { get; set; }

    public required string UpdatedByUserId { get; set; }

    /// <summary>Her yazmada veritabanı değiştirir; iki müşavirin düzeltmesi birbirini sessizce ezmez.</summary>
    public byte[] Version { get; private set; } = [];
}
