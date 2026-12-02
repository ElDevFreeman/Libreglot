using Libreglot.Application;
using Libreglot.Application.Abstractions;
using Libreglot.Infrastructure;
using Libreglot.Shared.Services;
using Libreglot.Web.Accounts;
using Libreglot.Web.Components;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var dataDir = Path.Combine(builder.Environment.ContentRootPath, "App_Data");

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddScoped<IUserContext, WebUserContext>();
builder.Services
    .AddApplication()
    .AddInfrastructure(Path.Combine(dataDir, "libreglot.db"));

builder.Services.AddScoped<ISpeechService, WebSpeechService>();
builder.Services.AddScoped<IAudioPlayer, WebAudioPlayer>();
builder.Services.AddScoped<SoundEffects>();

// Accounts: e-mail + password, and Google when credentials are configured
// (dotnet user-secrets set "Authentication:Google:ClientId" "…" and "Authentication:Google:ClientSecret" "…").
builder.Services.AddDbContext<AccountDbContext>(o => o.UseSqlite($"Data Source={Path.Combine(dataDir, "accounts.db")}"));
builder.Services.AddCascadingAuthenticationState();
var auth = builder.Services.AddAuthentication(o =>
{
    o.DefaultScheme = IdentityConstants.ApplicationScheme;
    o.DefaultSignInScheme = IdentityConstants.ExternalScheme;
});
auth.AddIdentityCookies();
if (builder.Configuration["Authentication:Google:ClientId"] is { Length: > 0 } googleId &&
    builder.Configuration["Authentication:Google:ClientSecret"] is { Length: > 0 } googleSecret)
{
    auth.AddGoogle(AccountEndpoints.GoogleScheme, o =>
    {
        o.ClientId = googleId;
        o.ClientSecret = googleSecret;
    });
}
builder.Services.AddIdentityCore<IdentityUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequireUppercase = false;
    })
    .AddEntityFrameworkStores<AccountDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/account/login";
    o.ExpireTimeSpan = TimeSpan.FromDays(60);
    o.SlidingExpiration = true;
});
builder.Services.AddScoped<IAccountService, WebAccountService>();
builder.Services.AddSingleton(new AdditionalRouteAssembly(typeof(Program).Assembly));

var app = builder.Build();

Directory.CreateDirectory(dataDir);
await app.Services.InitializeDatabaseAsync();
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<AccountDbContext>().Database.MigrateAsync();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseGuests();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();

if (app.Environment.IsDevelopment())
{
    // The SDK's hot reload script probes this route on every page; outside `dotnet watch` nothing serves it,
    // which logs a 404 in the browser console. Under `dotnet watch` its middleware answers first.
    app.MapGet("/_framework/dotnet-browser-tools/hot-reload-settings.json", () => Results.Json(new { hotReload = false }));
}

app.MapAccountEndpoints();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(
        typeof(Libreglot.Shared._Imports).Assembly);

app.Run();
