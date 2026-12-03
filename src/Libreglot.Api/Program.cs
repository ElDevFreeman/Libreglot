using Libreglot.Api;
using Libreglot.Api.Accounts;
using Libreglot.Infrastructure;
using Libreglot.Infrastructure.Persistence.Sqlite.Sync;
using Libreglot.Infrastructure.Postgres;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

var builder = WebApplication.CreateBuilder(args);

// Supabase → Connect → Session pooler, as a key/value string:
// "Host=aws-0-<region>.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<project>;Password=…;SSL Mode=Require"
// Locally: dotnet user-secrets set "ConnectionStrings:Libreglot" "…"; in production the LIBREGLOT_DB variable also works.
var connectionString = builder.Configuration.GetConnectionString("Libreglot") ?? builder.Configuration["LIBREGLOT_DB"]
    ?? throw new InvalidOperationException("Set the ConnectionStrings:Libreglot setting (PostgreSQL / Supabase).");

builder.Services.AddInfrastructure(o => o.UseLibreglotPostgres(connectionString));
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ServerSync>();

builder.Services.AddDbContext<AccountDbContext>(o => AccountDbContext.Configure(o, connectionString));
builder.Services.AddDataProtection().SetApplicationName("Libreglot").PersistKeysToDbContext<AccountDbContext>();

var auth = builder.Services.AddAuthentication(IdentityConstants.BearerScheme);
auth.AddBearerToken(IdentityConstants.BearerScheme, o =>
{
    o.BearerTokenExpiration = TimeSpan.FromHours(1);
    o.RefreshTokenExpiration = TimeSpan.FromDays(60);
});
// Only the Google round trip uses the external cookie, for the few seconds between leaving and coming back.
auth.AddCookie(IdentityConstants.ExternalScheme, o =>
{
    o.Cookie.Name = "libreglot.external";
    o.ExpireTimeSpan = TimeSpan.FromMinutes(10);
});
// Authentication:Google:ClientId / ClientSecret, from Google Cloud → Credentials → OAuth client (Web application),
// with https://<api host>/signin-google as an authorized redirect URI.
if (builder.Configuration["Authentication:Google:ClientId"] is { Length: > 0 } googleId &&
    builder.Configuration["Authentication:Google:ClientSecret"] is { Length: > 0 } googleSecret)
{
    auth.AddGoogle(AccountEndpoints.GoogleScheme, o =>
    {
        o.ClientId = googleId;
        o.ClientSecret = googleSecret;
        o.SignInScheme = IdentityConstants.ExternalScheme;
    });
}
builder.Services.AddAuthorization();
builder.Services.AddIdentityCore<IdentityUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequireUppercase = false;
    })
    .AddEntityFrameworkStores<AccountDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders()
    .AddApiEndpoints();

// Clients:Origins:0 = "https://libreglot.pages.dev", …
builder.Services.Configure<ClientOptions>(builder.Configuration.GetSection("Clients"));
var origins = builder.Configuration.GetSection("Clients:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(origins.Select(x => x.TrimEnd('/')).ToArray())
    .AllowAnyHeader()
    .AllowAnyMethod()));

builder.Services.AddLibreglotRateLimits();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

// Render, Fly, Azure… end TLS at their proxy; trust it to say the request was HTTPS (Google needs the right URL).
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<AccountDbContext>().Database.MigrateAsync();

app.UseForwardedHeaders();
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = e => e is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError
});
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/", () => "Libreglot API").ExcludeFromDescription();
app.MapHealthChecks("/health");
app.MapAccountEndpoints();
app.MapSyncEndpoints();
app.MapMusicEndpoints();

app.Run();

public partial class Program;
