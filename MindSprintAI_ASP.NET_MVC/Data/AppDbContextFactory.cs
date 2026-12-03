using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace MindSprintAI_ASP.NET_MVC.Data;

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public static string AuditConnectionString(string? connectionString) =>
        new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString ?? "") { MultipleActiveResultSets = false }.ConnectionString;
    private static readonly ServiceProvider ModelServices = new ServiceCollection()
        .Configure<IdentityOptions>(o => o.Stores.SchemaVersion = IdentitySchemaVersions.Version3).BuildServiceProvider();
    public static DbContextOptions<AppDbContext> BuildOptions(string connectionString) => new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlServer(AuditConnectionString(connectionString)).UseApplicationServiceProvider(ModelServices).Options;
    public AppDbContext CreateDbContext(string[] args) => new(BuildOptions(
        "Server=localhost;Database=MindSprintAI;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True"));
}
