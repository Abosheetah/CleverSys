using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CleverSys.Infrastructure.Persistence;

/// <summary>
/// Factory خاص بوقت التصميم — يستخدم لإنشاء واستخدام الـ Migration من سطر الأوامر.
/// يقرأ Connection String من متغير البيئة CleverSys_Conn أو يستخدم القيمة الافتراضية لتطوير محلي.
/// </summary>
public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("CleverSys_Conn")
            ?? "Server=localhost;Database=CleverSys;Trusted_Connection=True;TrustServerCertificate=True";

        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseSqlServer(
            connectionString,
            sql => sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName));

        return new AppDbContext(optionsBuilder.Options);
    }
}