using Libreglot.Infrastructure.Postgres;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Libreglot.Api.Accounts;

/// <summary>
/// Accounts (ASP.NET Core Identity) and the keys that protect the sign-in tokens, in their own schema so they can
/// be backed up and restored apart from the learning data. Keeping the keys in the database lets tokens survive
/// restarts and redeploys of the server.
/// </summary>
public sealed class AccountDbContext(DbContextOptions<AccountDbContext> options)
    : IdentityDbContext<IdentityUser>(options), IDataProtectionKeyContext
{
    public const string Schema = "accounts";

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema(Schema);
        base.OnModelCreating(builder);
    }

    public static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString, npgsql => npgsql
            .MigrationsHistoryTable("__EFMigrationsHistory", Schema)
            .EnableRetryOnFailure());
}

/// <summary>Used only by <c>dotnet ef</c>; it never connects.</summary>
internal sealed class DesignTimeAccountDbContextFactory : IDesignTimeDbContextFactory<AccountDbContext>
{
    public AccountDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AccountDbContext>();
        AccountDbContext.Configure(options, "Host=localhost;Database=libreglot_design");
        return new AccountDbContext(options.Options);
    }
}
