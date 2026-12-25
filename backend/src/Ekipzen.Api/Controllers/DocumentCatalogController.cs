using Ekipzen.Api.Hosting;
using Ekipzen.Domain.Documents;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Controllers;

/// <summary>Belge kategorileri ve türleri. Firmanın adresindedir, ileride firmaya göre değişebilir.</summary>
[ApiController]
[Route(TenantRoute.Prefix + "/belge-turleri")]
public sealed class DocumentCatalogController : ControllerBase
{
    [HttpGet]
    public IReadOnlyList<DocumentCategory> Get() => DocumentCatalog.Categories;
}
