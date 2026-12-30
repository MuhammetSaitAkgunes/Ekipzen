using Ekipzen.Application.Common.Email;
using Ekipzen.Application.Common.Exceptions;
using Ekipzen.Infrastructure;
using Ekipzen.Infrastructure.Tenancy;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Ekipzen.Api.Middleware;

/// <summary>
/// Bilinen istisnaları ProblemDetails yanıtına çevirir. Bilinmeyenlere dokunmaz; onları
/// çerçeve loglar ve ayrıntısız 500 döner.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (httpContext.RequestAborted.IsCancellationRequested
            && (SqlErrors.IsCanceledCommand(exception) || exception is EmailNotSentException { InnerException: OperationCanceledException }))
        {
            // Çerçeve bırakılan isteği kendisi 499 yazar, ama yalnız OperationCanceledException gelirse. Kimse yanıtı beklemiyor.
            logger.LogInformation("İstek bırakıldı, süren iş iptal edildi.");
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        ProblemDetails? problem = exception switch
        {
            ValidationException validation => new ValidationProblemDetails(ErrorsByField(validation))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Doğrulama hatası.",
            },
            UnauthorizedException unauthorized => WithCode(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = exception.Message,
            }, unauthorized.Code),
            ForbiddenException forbidden => WithCode(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = exception.Message,
            }, forbidden.Code),
            NotFoundException => new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = exception.Message,
            },
            TenantUnavailableException => new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Firmanın verisine şu an ulaşılamıyor. Biraz sonra yeniden deneyin.",
            },
            ConflictException conflict => WithRecord(WithCode(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = exception.Message,
            }, conflict.Code), conflict.RecordId),
            _ when SqlErrors.IsDeadlock(exception) => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Aynı anda başka bir işlem yapıldığı için tamamlanamadı. Yeniden deneyin.",
            },
            _ => null,
        };

        if (problem is null)
        {
            return false;
        }

        // Çerçeve, yanıta çevrilen istisnayı loglamaz; firmanın neden kapalı olduğu yalnız burada kalır.
        if (exception is TenantUnavailableException)
        {
            logger.LogError(exception, "Firma verisine ulaşılamadı.");
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
        });
    }

    private static ProblemDetails WithCode(ProblemDetails problem, string? code)
    {
        if (code is not null)
        {
            problem.Extensions["code"] = code;
        }

        return problem;
    }

    private static ProblemDetails WithRecord(ProblemDetails problem, int? recordId)
    {
        if (recordId is not null)
        {
            problem.Extensions["recordId"] = recordId;
        }

        return problem;
    }

    private static Dictionary<string, string[]> ErrorsByField(ValidationException exception) =>
        exception.Errors
            .GroupBy(e => e.PropertyName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
}
