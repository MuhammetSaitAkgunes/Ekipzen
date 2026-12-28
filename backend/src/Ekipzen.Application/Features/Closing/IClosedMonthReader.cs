using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Closing;
using Ekipzen.Domain.Timesheets;

namespace Ekipzen.Application.Features.Closing;

/// <summary>Kapanmış ayın donmuş hali. Müşavirin programına giden dosya ve bordro ayı yalnız buradan okur.</summary>
public interface IClosedMonthReader
{
    /// <returns>Ay kapalı değilse <c>null</c>; yeniden açılmış ay da kapalı değildir.</returns>
    /// <exception cref="ConflictException">Donmuş kayıt bu firmanın anahtarlarıyla açılamıyor.</exception>
    Task<ClosedMonth?> FindAsync(TimesheetMonth month, CancellationToken cancellationToken);
}
