using System.ComponentModel.DataAnnotations;

namespace Ekipzen.Infrastructure.Email;

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    [Required]
    public string Host { get; init; } = string.Empty;

    /// <summary>587 StartTls ile, 465 doğrudan TLS ile (<see cref="UseStartTls"/> = false).</summary>
    [Range(1, 65535)]
    public int Port { get; init; } = 587;

    public bool UseStartTls { get; init; } = true;

    /// <summary>Boşsa kimlik doğrulaması yapılmaz.</summary>
    public string User { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    [Required, EmailAddress]
    public string From { get; init; } = string.Empty;

    public string FromName { get; init; } = "Ekipzen";
}
