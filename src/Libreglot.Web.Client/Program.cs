using System.Reflection;
using Libreglot.Application;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Accounts;
using Libreglot.Application.Sync;
using Libreglot.Content;
using Libreglot.Shared;
using Libreglot.Shared.Services;
using Libreglot.Web.Client;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<Routes>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var site = new Uri(builder.HostEnvironment.BaseAddress);
var api = Uri.TryCreate(builder.Configuration["Api"], UriKind.Absolute, out var address)
    ? new Uri(address.AbsoluteUri.TrimEnd('/') + "/")
    : null;

// Optional LibreTranslate fallback ("LibreTranslate": { "Url": "https://...", "Key": "..." } in appsettings.json).
var libreTranslate = Uri.TryCreate(builder.Configuration["LibreTranslate:Url"], UriKind.Absolute, out var libre)
    ? new Uri(libre.AbsoluteUri.TrimEnd('/') + "/")
    : null;
builder.Services.AddApplication(libreTranslate, builder.Configuration["LibreTranslate:Key"]);

// Course content: static files next to the app, downloaded as they're needed and in the background.
var files = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
    .First(a => a.Key == "LibreglotContent").Value!.Split(';');
var content = new HttpContentSource(new HttpClient { BaseAddress = site }, files);
builder.Services.AddSingleton<IContentSource>(content);
builder.Services.AddCourseContent();

// Progress: in the browser (IndexedDB), synced through the API when signed in.
builder.Services.AddSingleton<ILocalStorage, IndexedDbStorage>();
builder.Services.AddSingleton<LocalChanges>();
builder.Services.AddSingleton<LocalStore>();
builder.Services.AddSingleton<IPracticeSessionRepository>(sp => sp.GetRequiredService<LocalStore>());
builder.Services.AddSingleton<IReviewRepository>(sp => sp.GetRequiredService<LocalStore>());
builder.Services.AddSingleton<ISongRepository>(sp => sp.GetRequiredService<LocalStore>());
builder.Services.AddSingleton<IPreferenceStore>(sp => sp.GetRequiredService<LocalStore>());
builder.Services.AddSingleton<ISyncStore>(sp => sp.GetRequiredService<LocalStore>());

builder.Services.AddSingleton<ITokenStore, BrowserTokenStore>();
builder.Services.AddSingleton(sp => new LibreglotApi(
    new HttpClient { BaseAddress = api, Timeout = TimeSpan.FromSeconds(30) },
    sp.GetRequiredService<ITokenStore>(), sp.GetRequiredService<TimeProvider>()));
builder.Services.AddSingleton<AccountSession>();
builder.Services.AddScoped<IBrowserSignIn, RedirectSignIn>();
// Without an API, the site itself answers /music/* (Cloudflare Pages Functions, see functions/music).
builder.Services.AddSingleton<IMusicLookup>(new ApiMusicLookup(new HttpClient { BaseAddress = api ?? site, Timeout = TimeSpan.FromMinutes(1) }));

builder.Services.AddScoped<ISpeechService, WebSpeechService>();
builder.Services.AddScoped<ISpeechRecognizer, WebSpeechRecognizer>();
builder.Services.AddScoped<IAudioPlayer, WebAudioPlayer>();
builder.Services.AddScoped<SoundEffects>();

var host = builder.Build();

await host.Services.GetRequiredService<LocalStore>().LoadAsync();
var session = host.Services.GetRequiredService<AccountSession>();
_ = session.StartAsync();
await BrowserEvents.WatchAsync(host.Services, session);
_ = content.PrefetchAsync();

await host.RunAsync();
