using Ekipzen.Domain.Platform;

namespace Ekipzen.Application.Common;

/// <summary>
/// İsteği yapan kişinin adresteki firmaya erişimi. Her istekte erişim kaydından okunur, oturumda
/// taşınmaz. Erişim kapısından geçmemiş bir işlemde <see cref="InvalidOperationException"/> fırlatır.
/// </summary>
public interface ICurrentAccess
{
    string CompanyName { get; }

    AccessRole Role { get; }
}
