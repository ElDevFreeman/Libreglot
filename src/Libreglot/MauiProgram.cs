using System.Reflection;
using Libreglot.Application;
using Libreglot.Application.Abstractions;
using Libreglot.Application.Accounts;
using Libreglot.Accounts;
using Libreglot.Infrastructure;
using Libreglot.Services;
using Microsoft.Extensions.Logging;

namespace Libreglot;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("SpaceGrotesk-Bold.ttf", "SpaceGroteskBold");
            });

        builder.Services.AddMauiBlazorWebView();

        builder.Services
            .AddApplication()
            .AddInfrastructure(Path.Combine(FileSystem.AppDataDirectory, "libreglot.db"));

        builder.Services.AddSingleton<ISpeechService, MauiSpeechService>();
        builder.Services.AddScoped<IAudioPlayer, Libreglot.Shared.Services.WebAudioPlayer>();
        builder.Services.AddScoped<Libreglot.Shared.Services.SoundEffects>();
        builder.Services.AddSingleton<Libreglot.Shared.Services.IAppUpdates, GitHubAppUpdates>();
#if WINDOWS
        builder.Services.AddSingleton<Libreglot.Shared.Services.IWindowChrome, Libreglot.WinUI.WindowsTitleBar>();
        builder.Services.AddSingleton<ISpeechRecognizer, Libreglot.WinUI.WindowsSpeechRecognizer>();
#else
        builder.Services.AddSingleton<ISpeechRecognizer, MauiSpeechRecognizer>();
#endif

        // Accounts and sync: the progress stays on the device and syncs with the API when there's a connection.
        builder.Services.AddSingleton<ITokenStore, SecureTokenStore>();
        builder.Services.AddSingleton<IBrowserSignIn, BrowserSignIn>();
        builder.Services.AddSingleton(sp => new LibreglotApi(
            new HttpClient { BaseAddress = ApiAddress(), Timeout = TimeSpan.FromSeconds(30) },
            sp.GetRequiredService<ITokenStore>(), sp.GetRequiredService<TimeProvider>()));
        builder.Services.AddSingleton<AccountSession>();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();

        // Small local DB: migrating synchronously at startup keeps the first page consistent.
        app.Services.InitializeDatabaseAsync().GetAwaiter().GetResult();

        var session = app.Services.GetRequiredService<AccountSession>();
        _ = session.StartAsync();
        Connectivity.Current.ConnectivityChanged += (_, e) =>
        {
            if (e.NetworkAccess == NetworkAccess.Internet) _ = session.SyncAsync();
        };

        return app;
    }

    /// <summary>
    /// The API to use: LIBREGLOT_API_URL when set (the Windows launch profiles in Properties/launchSettings.json;
    /// "none" runs without an API), otherwise the <c>LibreglotApiUrl</c> the app was built with (see Libreglot.csproj).
    /// </summary>
    private static Uri? ApiAddress()
    {
        var value = Environment.GetEnvironmentVariable("LIBREGLOT_API_URL") is { Length: > 0 } fromProfile
            ? fromProfile
            : typeof(MauiProgram).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "LibreglotApiUrl")?.Value;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) return null;
        return uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");
    }
}
