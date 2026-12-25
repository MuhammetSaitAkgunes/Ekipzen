namespace Ekipzen.Application.Common;

/// <param name="Total">Süzgece uyan bütün kayıtların sayısı, yalnız bu sayfanınki değil.</param>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
