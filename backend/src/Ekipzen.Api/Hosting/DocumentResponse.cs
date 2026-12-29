using Ekipzen.Application.Features.Documents;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Ekipzen.Api.Hosting;

/// <summary>Verilen her dosyanın tek yanıt biçimi: her zaman ek olarak, betik sayılmayan sabit türle.</summary>
public static class DocumentResponse
{
    public static FileContentResult Attachment(this ControllerBase controller, DocumentFile file) =>
        controller.Attachment(file.Content, file.FileName, file.ContentType);

    public static FileContentResult Attachment(this ControllerBase controller, byte[] content, string fileName, string contentType)
    {
        // Ad sonuca verilseydi çerçeve onu günlüğe yazardı.
        var disposition = new ContentDispositionHeaderValue("attachment");
        disposition.SetHttpFileName(fileName);
        controller.Response.Headers.ContentDisposition = disposition.ToString();
        return controller.File(content, contentType);
    }
}
