using Ekipzen.Application.Features.Documents;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Ekipzen.Api.Hosting;

/// <summary>Arşivdeki dosyanın tek yanıt biçimi: her zaman ek olarak, betik sayılmayan sabit türle.</summary>
public static class DocumentResponse
{
    public static FileContentResult Attachment(this ControllerBase controller, DocumentFile file)
    {
        // Ad sonuca verilseydi çerçeve onu günlüğe yazardı.
        var disposition = new ContentDispositionHeaderValue("attachment");
        disposition.SetHttpFileName(file.FileName);
        controller.Response.Headers.ContentDisposition = disposition.ToString();
        return controller.File(file.Content, file.ContentType);
    }
}
