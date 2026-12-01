using Libreglot.Application;
using Libreglot.Application.Abstractions;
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
#if WINDOWS
        builder.Services.AddSingleton<Libreglot.Shared.Services.IWindowChrome, Libreglot.WinUI.WindowsTitleBar>();
#endif

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();

        // Small local DB: migrating synchronously at startup keeps the first page consistent.
        app.Services.InitializeDatabaseAsync().GetAwaiter().GetResult();

        return app;
    }
}
