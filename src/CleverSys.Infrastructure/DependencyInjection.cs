using CleverSys.Application.Abstractions;
using CleverSys.Application.Services;
using CleverSys.Infrastructure.Persistence;
using CleverSys.Infrastructure.Persistence.Repositories;
using CleverSys.Infrastructure.Persistence.Seed;
using CleverSys.Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CleverSys.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(
                connectionString,
                sql => sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));

        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddScoped<ICurrentUser, SessionCurrentUser>();
        services.AddScoped<INumberSequenceAllocator, DatabaseNumberSequenceAllocator>();
        services.AddScoped<INumberGenerator, SequentialNumberGenerator>();
        services.AddSingleton<IWhatsAppSender, WhatsAppSender>();

        services.AddScoped<INotificationHandler<DomainEventNotification>, DomainEventNotificationHandler>();

        services.AddScoped<DbSeeder>();
        services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();

        services.AddScoped<IPurgeDataService, PurgeDataService>();
        services.AddScoped<IFifoCostService, FifoCostService>();

        services.AddScoped<ILicenseVerifier, RsaLicenseVerifier>();

        return services;
    }
}
