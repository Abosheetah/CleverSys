using CleverSys.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Infrastructure.Persistence;

public sealed class DatabaseInitializer(AppDbContext context, DbSeeder seeder) : IDatabaseInitializer
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await context.Database.MigrateAsync(ct);
        await seeder.SeedAsync(ct);
    }
}