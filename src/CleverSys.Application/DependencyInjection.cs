using System.Reflection;
using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Application.Common.Behaviors;
using CleverSys.Application.Features.SalesNotes;
using CleverSys.Application.Services.Barcode;
using CleverSys.Application.Services.PartnerLedger;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));

        services.AddValidatorsFromAssembly(assembly);

        // بوابة واحدة لكل أمر كتابة: الصلاحية أولاً، ثم الترخيص، قبل أي أثر جانبي.
        // تنفيذ بوابة الترخيص (LicenseGate) يُسجَّل في طبقة Infrastructure لأنه يقرأ قاعدة البيانات.
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(PermissionBehavior<,>));

        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped<ScopedRequestGate>();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ScopedRequestGateBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ConcurrencyRetryBehavior<,>));

        services.AddScoped<IAccountingPeriodGuard, AccountingPeriodGuard>();
        services.AddScoped<IPostingService, PostingService>();
        services.AddScoped<CleverSys.Application.Features.Backup.BackupRunner>();
        services.AddScoped<IAccountDefaultsService, AccountDefaultsService>();
        services.AddScoped<ISalesNotePostingService, SalesNotePostingService>();

        services.AddScoped<IBarcodeGeneratorService, BarcodeGeneratorService>();
        services.AddScoped<IBarcodeImageService, BarcodeImageService>();
        services.AddScoped<IInternalBarcodeNumberGenerator, InternalBarcodeNumberGenerator>();
        services.AddScoped<IPartnerLedgerService, PartnerLedgerService>();

        RegisterDomainEventHandlers(services, assembly);

        return services;
    }

    private static void RegisterDomainEventHandlers(IServiceCollection services, Assembly assembly)
    {
        foreach (var type in assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition)
            {
                continue;
            }

            var closedHandlerInterfaces = type.GetInterfaces()
                .Where(i => i.IsGenericType
                            && i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>));

            foreach (var handlerInterface in closedHandlerInterfaces)
            {
                services.AddScoped(handlerInterface, type);
            }
        }
    }
}
