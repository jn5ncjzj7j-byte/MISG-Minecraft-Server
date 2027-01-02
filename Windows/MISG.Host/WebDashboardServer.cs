using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;

namespace MISG.Host;

internal sealed class WebDashboardServer : IAsyncDisposable
{
    private readonly MainForm _host;
    private readonly WebApplication _app;
    private readonly ConcurrentDictionary<string, DateTime> _sessions = new(StringComparer.Ordinal);
    private readonly string _pin;
    private const string SessionCookie = "MISG.Web.Session";
    public int Port { get; }

    public WebDashboardServer(MainForm host)
    {
        _host = host;
        var config = Path.Combine(PortablePaths.Root, "data", "config");
        Directory.CreateDirectory(config);
        var pinPath = Path.Combine(config, "web-dashboard.pin");
        _pin = File.Exists(pinPath) ? File.ReadAllText(pinPath).Trim() : "";
        if (_pin.Length != 6 || !_pin.All(char.IsDigit))
            _pin = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        File.WriteAllText(pinPath, _pin);
        Port = FindAvailablePort();
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://0.0.0.0:" + Port);
        _app = builder.Build();
        MapRoutes();
    }

    public string GetPin() => _pin;
    public Task StartAsync() => _app.StartAsync();

    private void MapRoutes()
    {
        _app.MapGet("/", () => Results.Content(Page, "text/html; charset=utf-8"));
        _app.MapPost("/api/login", async context =>
        {
            var request = await JsonSerializer.DeserializeAsync<LoginRequest>(context.Request.Body);
            if (request is null || !FixedEquals(request.Pin ?? "", _pin))
            {
                context.Response.StatusCode = 401;
                await context.Response.WriteAsJsonAsync(new { error = "Incorrect PIN" });
                return;
            }
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            _sessions[token] = DateTime.UtcNow.AddHours(12);
            context.Response.Cookies.Append(SessionCookie, token, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = false, Path = "/", Expires = DateTimeOffset.UtcNow.AddHours(12) });
            await context.Response.WriteAsJsonAsync(new { success = true });
        });
        _app.MapGet("/api/servers", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = 401; return; }
            await context.Response.WriteAsJsonAsync(_host.GetWebServerState());
        });
        _app.MapPost("/api/servers/{id}/start", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = 401; return; }
            try { await _host.StartWebServerAsync(context.Request.RouteValues["id"]?.ToString() ?? ""); await context.Response.WriteAsJsonAsync(new { success = true }); }
            catch (Exception ex) { context.Response.StatusCode = 400; await context.Response.WriteAsJsonAsync(new { error = ex.Message }); }
        });
        _app.MapPost("/api/servers/{id}/stop", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = 401; return; }
            try { await _host.StopWebServerAsync(context.Request.RouteValues["id"]?.ToString() ?? ""); await context.Response.WriteAsJsonAsync(new { success = true }); }
            catch (Exception ex) { context.Response.StatusCode = 400; await context.Response.WriteAsJsonAsync(new { error = ex.Message }); }
        });
        _app.MapPost("/api/shutdown", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = 401; return; }
            await context.Response.WriteAsJsonAsync(new { success = true });
            _ = Task.Run(async () => { await Task.Delay(250); _host.ShutdownWebOnly(); });
        });
        _app.MapPost("/api/servers/{id}/command", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = 401; return; }
            var request = await JsonSerializer.DeserializeAsync<CommandRequest>(context.Request.Body);
            if (request is null || string.IsNullOrWhiteSpace(request.Command) || request.Command.Length > 512) { context.Response.StatusCode = 400; await context.Response.WriteAsJsonAsync(new { error = "Enter a valid server command." }); return; }
            try { await _host.SendWebServerCommandAsync(context.Request.RouteValues["id"]?.ToString() ?? "", request.Command); await context.Response.WriteAsJsonAsync(new { success = true }); }
            catch (Exception ex) { context.Response.StatusCode = 400; await context.Response.WriteAsJsonAsync(new { error = ex.Message }); }
        });
    }

    private bool IsAuthenticated(HttpContext context)
    {
        return context.Request.Cookies.TryGetValue(SessionCookie, out var token) && _sessions.TryGetValue(token, out var expiry) && expiry > DateTime.UtcNow;
    }

    private static bool FixedEquals(string left, string right)
    {
        var a = Encoding.UTF8.GetBytes(left);
        var b = Encoding.UTF8.GetBytes(right);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    private static int FindAvailablePort()
    {
        using var listener = new TcpListener(IPAddress.Any, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private sealed record LoginRequest(string? Pin);
    private sealed record CommandRequest(string Command);

    private const string Page = """
<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>MISG Server Dashboard</title>
<style>:root{color-scheme:dark;font-family:Segoe UI,Arial,sans-serif;background:#0e1118;color:#f5f7fb}body{margin:0;padding:24px;max-width:900px;margin:auto}h1{font-size:28px}.panel{background:#171c27;border:1px solid #30394b;border-radius:14px;padding:18px;margin:14px 0}input,button{font:inherit;border-radius:8px;padding:11px;border:1px solid #3b465c;background:#222a39;color:white}button{cursor:pointer;background:#695cff;border:0;margin:4px}.muted{color:#aab5c8}.hidden{display:none}.status{color:#67d6a1}.server{display:flex;gap:12px;align-items:center;justify-content:space-between;flex-wrap:wrap}</style></head><body>
<h1>MISG Server Dashboard</h1><p class="muted">Manage Minecraft servers on this device.</p>
<section id="login" class="panel"><h2>Enter access PIN</h2><input id="pin" inputmode="numeric" maxlength="6" placeholder="6-digit PIN"><button onclick="login()">Connect</button><p id="loginError"></p></section>
<section id="dashboard" class="hidden"><div class="panel"><button onclick="refresh()">Refresh</button><button onclick="shutdown()">Stop Web Host</button><span id="notice" class="muted"></span></div><div id="servers"></div></section>
<script>
async function api(path,options={}){const r=await fetch(path,{...options,headers:{'Content-Type':'application/json',...(options.headers||{})}});const d=await r.json().catch(()=>({}));if(!r.ok)throw Error(d.error||'Request failed');return d}
async function login(){try{await api('/api/login',{method:'POST',body:JSON.stringify({pin:document.getElementById('pin').value})});document.getElementById('login').classList.add('hidden');document.getElementById('dashboard').classList.remove('hidden');await refresh()}catch(e){document.getElementById('loginError').textContent=e.message}}
async function refresh(){try{const list=await api('/api/servers');document.getElementById('servers').innerHTML=list.map(s=>'<div class="panel"><div class="server"><div><h2>'+esc(s.name)+'</h2><div class="muted">'+esc(s.edition)+' · '+esc(s.version)+'</div><div class="status">'+(s.running?'RUNNING':'OFFLINE')+'</div></div><button onclick="action(\\''+s.id+'\\',\\''+(s.running?'stop':'start')+'\\')">'+(s.running?'Stop':'Start')+'</button></div><form onsubmit="command(event,\\''+s.id+'\\')"><input placeholder="Server console command" id="cmd-'+s.id+'"><button>Send</button></form></div>').join('')||'<div class="panel">No servers found. Create a server with MISG first.</div>'}catch(e){document.getElementById('notice').textContent=e.message}}
async function action(id,verb){try{await api('/api/servers/'+id+'/'+verb,{method:'POST'});await refresh()}catch(e){alert(e.message)}}
async function command(e,id){e.preventDefault();const i=document.getElementById('cmd-'+id);try{await api('/api/servers/'+id+'/command',{method:'POST',body:JSON.stringify({command:i.value})});i.value=''}catch(err){alert(err.message)}}
async function shutdown(){if(confirm('Stop the MISG Web Host on this PC?')){await api('/api/shutdown',{method:'POST'});document.body.innerHTML='<h1>Web Host stopped</h1><p>You can close this page.</p>'}}
function esc(v){return String(v??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]))}
</script></body></html>
""";
}
