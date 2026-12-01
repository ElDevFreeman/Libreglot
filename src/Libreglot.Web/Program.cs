using Libreglot.Application;
using Libreglot.Application.Abstractions;
using Libreglot.Infrastructure;
using Libreglot.Shared.Services;
using Libreglot.Web.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services
    .AddApplication()
    .AddInfrastructure(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "libreglot.db"));

builder.Services.AddScoped<ISpeechService, WebSpeechService>();
builder.Services.AddScoped<IAudioPlayer, WebAudioPlayer>();
builder.Services.AddScoped<SoundEffects>();

var app = builder.Build();

Directory.CreateDirectory(Path.Combine(builder.Environment.ContentRootPath, "App_Data"));
await app.Services.InitializeDatabaseAsync();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(
        typeof(Libreglot.Shared._Imports).Assembly);

app.Run();
