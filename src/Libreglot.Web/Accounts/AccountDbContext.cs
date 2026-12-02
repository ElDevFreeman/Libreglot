using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Libreglot.Web.Accounts;

/// <summary>Web accounts (ASP.NET Core Identity). Kept in its own SQLite file, apart from the learning data.</summary>
public sealed class AccountDbContext(DbContextOptions<AccountDbContext> options) : IdentityDbContext<IdentityUser>(options);

/// <summary>Used only by <c>dotnet ef</c> at design time.</summary>
internal sealed class DesignTimeAccountDbContextFactory : IDesignTimeDbContextFactory<AccountDbContext>
{
    public AccountDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AccountDbContext>().UseSqlite("Data Source=design-time-accounts.db").Options);
}
