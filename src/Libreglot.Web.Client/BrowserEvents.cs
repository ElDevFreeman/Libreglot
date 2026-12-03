using Libreglot.Application.Accounts;
using Microsoft.JSInterop;

namespace Libreglot.Web.Client;

/// <summary>Syncs when the browser gets its connection back and when the learner returns to the tab.</summary>
internal sealed class BrowserEvents(AccountSession session)
{
    public static async Task WatchAsync(IServiceProvider services, AccountSession session)
    {
        var js = services.GetRequiredService<IJSRuntime>();
        await js.InvokeVoidAsync("libreglotWatch", DotNetObjectReference.Create(new BrowserEvents(session)));
    }

    [JSInvokable]
    public Task Resume() => session.SyncAsync();
}
