using System.Reflection;

namespace Libreglot.Shared.Services;

/// <param name="Email">The signed-in account, or <c>null</c> for a guest.</param>
/// <param name="GoogleEnabled">The host has Google credentials configured.</param>
public sealed record AccountInfo(string? Email, bool GoogleEnabled)
{
    public bool SignedIn => Email is not null;
}

/// <summary>
/// Accounts exist only where several people share one app (the web). The device app doesn't register this,
/// so the account menu stays hidden there.
/// </summary>
public interface IAccountService
{
    Task<AccountInfo> GetAsync();
}

/// <summary>Extra assemblies with routable pages that only one host has (e.g. the web sign-in pages).</summary>
public sealed record AdditionalRouteAssembly(Assembly Assembly);
