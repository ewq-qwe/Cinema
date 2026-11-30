using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Auth.Api.Data;

/// <summary>Для `dotnet ef migrations add`: контекст без запуску застосунку (рядок підключення не потрібен для генерації міграцій).</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=localhost;Database=IdentityDb;Trusted_Connection=True;TrustServerCertificate=True")
            .Options);
}
