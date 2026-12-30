using Ekipzen.Application.Common;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Domain.Platform;

namespace Ekipzen.Application.Features.Retention;

/// <remarks>
/// Silinen belge geri gelmez; kararı, verinin sorumlusu olan firma verir. Müşavir listeyi de görmez: burada yapabileceği bir
/// iş yoktur. Ona açılacaksa yalnız okuyan isteklerin denetimi buradan ayrılır.
/// </remarks>
internal static class RetentionAccess
{
    /// <summary>Hiçbir kayda bakmadan önce çağrılır; yanıt, numaranın var olup olmadığını ele vermez.</summary>
    /// <exception cref="ForbiddenException">Kişi firmanın yetkilisi değil.</exception>
    public static void RequireCompanyAdmin(this ICurrentAccess access)
    {
        if (access.Role != AccessRole.CompanyAdmin)
        {
            throw new ForbiddenException(
                "Saklama süresini ve süresi dolan belgeleri yalnız firmanın yetkilisi görür.", ErrorCodes.CompanyAdminRequired);
        }
    }
}
