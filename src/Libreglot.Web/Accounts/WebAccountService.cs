using Libreglot.Application.Abstractions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Authorization;
using Libreglot.Shared.Services;

namespace Libreglot.Web.Accounts;

internal sealed class WebAccountService(AuthenticationStateProvider auth, IAuthenticationSchemeProvider schemes) : IAccountService
{
    public async Task<AccountInfo> GetAsync()
    {
        var user = (await auth.GetAuthenticationStateAsync()).User;
        var google = await schemes.GetSchemeAsync(AccountEndpoints.GoogleScheme) is not null;
        return new AccountInfo(user.Identity?.IsAuthenticated == true ? user.Identity.Name : null, google);
    }
}
