using Libreglot.Application.Sync;
using Microsoft.JSInterop;

namespace Libreglot.Web.Client;

/// <summary>
/// The progress in the browser's IndexedDB (wwwroot/js/storage.js). Where it isn't available (some private modes)
/// the progress lives in memory until the tab closes; signing in still keeps it.
/// </summary>
internal sealed class IndexedDbStorage(IJSRuntime js) : ILocalStorage
{
    private IJSObjectReference? _module;
    private bool _broken;

    public async Task<IReadOnlyDictionary<string, string>> LoadAsync()
    {
        try
        {
            return await (await ModuleAsync()).InvokeAsync<Dictionary<string, string>>("load");
        }
        catch (JSException)
        {
            _broken = true;
            return new Dictionary<string, string>();
        }
    }

    public async Task SaveAsync(IReadOnlyDictionary<string, string?> changes)
    {
        if (_broken || changes.Count == 0) return;
        try
        {
            await (await ModuleAsync()).InvokeVoidAsync("save", changes);
        }
        catch (JSException)
        {
            _broken = true;
        }
    }

    private async Task<IJSObjectReference> ModuleAsync() =>
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/storage.js");
}
