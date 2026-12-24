using FluentValidation;
using MediatR;

namespace Ekipzen.Application.Common.Behaviors;

/// <summary>İsteği işleyiciden önce doğrular; hata varsa <see cref="ValidationException"/> fırlatır (400).</summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(validators.Select(v => v.ValidateAsync(context, cancellationToken)));
        var failures = results.SelectMany(r => r.Errors).ToList();

        return failures.Count > 0 ? throw new ValidationException(failures) : await next();
    }
}
