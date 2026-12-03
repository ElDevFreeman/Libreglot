using Libreglot.Application.Accounts;

namespace Libreglot.Accounts;

#if WINDOWS
/// <summary>
/// WebAuthenticator doesn't work in Windows desktop apps, so the app listens on a loopback port for the browser to
/// come back (RFC 8252), as desktop apps usually do.
/// </summary>
internal sealed class BrowserSignIn : IBrowserSignIn
{
    public async Task<string?> GetGoogleCodeAsync(Func<string, Uri> startUri, CancellationToken ct = default)
    {
        var port = FreePort();
        var callback = $"http://localhost:{port}/";
        using var listener = new System.Net.HttpListener();
        listener.Prefixes.Add(callback);
        listener.Start();

        await Launcher.Default.OpenAsync(startUri(callback));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        System.Net.HttpListenerContext context;
        try
        {
            context = await listener.GetContextAsync().WaitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            return null;
        }

        var query = System.Web.HttpUtility.ParseQueryString(context.Request.Url?.Query ?? "");
        var code = query["code"];
        var page = "<!doctype html><meta charset=utf-8><title>Libreglot</title>"
                   + "<body style=\"font-family:sans-serif;text-align:center;padding:4rem\"><h1>"
                   + (code is null ? "No se pudo iniciar sesión" : "¡Listo!")
                   + "</h1><p>Ya puedes cerrar esta pestaña y volver a Libreglot.</p>";
        var bytes = System.Text.Encoding.UTF8.GetBytes(page);
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.ContentLength64 = bytes.Length;
        await context.Response.OutputStream.WriteAsync(bytes, ct);
        context.Response.Close();

        if (code is null) throw new ApiException("external");
        return code;
    }

    private static int FreePort()
    {
        var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        probe.Start();
        var port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }
}
#else
/// <summary>The system's sign-in browser sheet, which comes back on the app's <c>libreglot://</c> scheme.</summary>
internal sealed class BrowserSignIn : IBrowserSignIn
{
    public const string Callback = "libreglot://auth";

    public async Task<string?> GetGoogleCodeAsync(Func<string, Uri> startUri, CancellationToken ct = default)
    {
        WebAuthenticatorResult result;
        try
        {
            result = await WebAuthenticator.Default.AuthenticateAsync(startUri(Callback), new Uri(Callback));
        }
        catch (TaskCanceledException)
        {
            return null;
        }
        return result.Properties.TryGetValue("code", out var code) ? code : throw new ApiException("external");
    }
}
#endif
