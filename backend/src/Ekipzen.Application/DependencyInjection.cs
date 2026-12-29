using System.Globalization;
using Ekipzen.Application.Common.Behaviors;
using Ekipzen.Application.Features.Personnel.Occupations;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ekipzen.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        // Doğrulama mesajları sunucunun diline göre değişmesin.
        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("tr");

        services.AddValidatorsFromAssembly(assembly);
        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssembly(assembly);
            configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddSingleton(_ => OccupationList.ReadOfficial());

        return services;
    }
}
