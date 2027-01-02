using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;

using MISG.Host;

namespace MISG.WebHost;

internal sealed class WebDashboardServer : IAsyncDisposable
{
    private readonly WebHostService _host;
    private readonly WebApplication _app;
    private readonly ConcurrentDictionary<string, DateTime> _sessions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, LoginAttempt> _loginAttempts = new(StringComparer.Ordinal);
    private readonly string _pin;
    private readonly int _requestedPort;
    private readonly string _lastPinHashPath;
    private const string SessionCookie = "MISG.Web.Session";
    public int Port { get; private set; }

    public WebDashboardServer(WebHostService host)
    {
        _host = host;
        var config = Path.Combine(PortablePaths.Root, "data", "config");
        Directory.CreateDirectory(config);
        _lastPinHashPath = Path.Combine(config, "web-dashboard.last-pin.sha256");
        var previousPinHash = File.Exists(_lastPinHashPath) ? File.ReadAllText(_lastPinHashPath).Trim() : "";
        _pin = CreateSessionPin(previousPinHash);
        var lastPortPath = Path.Combine(config, "web-dashboard.last-port");
        var lastPort = File.Exists(lastPortPath) && int.TryParse(File.ReadAllText(lastPortPath).Trim(), out var parsed) ? parsed : 0;
        _requestedPort = FindAvailablePort(lastPort);
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(options => options.ListenAnyIP(_requestedPort));
        _app = builder.Build();
        MapRoutes();
    }

    public string GetPin() => _pin;

    public async Task StartAsync()
    {
        await _app.StartAsync();
        Port = _requestedPort;
        var config = Path.Combine(PortablePaths.Root, "data", "config");
        File.WriteAllText(Path.Combine(config, "web-dashboard.last-port"), Port.ToString());
        File.WriteAllText(_lastPinHashPath, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_pin))));
    }

    private static string CreateSessionPin(string previousHash)
    {
        for (var attempt = 0; attempt < 32; attempt++)
        {
            var pin = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pin)));
            if (!string.Equals(hash, previousHash, StringComparison.OrdinalIgnoreCase))
                return pin;
        }
        throw new InvalidOperationException("A new Web Dashboard PIN could not be generated.");
    }

    private static int FindAvailablePort(int previousPort)
    {
        for (var attempt = 0; attempt < 32; attempt++)
        {
            using var listener = new TcpListener(IPAddress.Any, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            if (port != previousPort)
                return port;
        }
        throw new InvalidOperationException("A new Web Dashboard port could not be selected.");
    }

    private void MapRoutes()
    {
        _app.Use(async (context, next) =>
        {
            var remote = context.Connection.RemoteIpAddress;
            if (remote is null || (!IPAddress.IsLoopback(remote) && !IsPrivateIpv4(remote.MapToIPv4())))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            await next();
        });
        _app.MapGet("/", () => Results.Content(Page, "text/html; charset=utf-8"));
        _app.MapPost("/api/login", async context =>
        {
            var key = context.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "unknown";
            var now = DateTime.UtcNow;
            var attempt = _loginAttempts.GetOrAdd(key, _ => new LoginAttempt(0, DateTime.MinValue));
            if (attempt.BlockedUntil > now)
            {
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.Response.WriteAsJsonAsync(new { error = "Too many attempts. Wait one minute and try again." });
                return;
            }
            LoginRequest? request;
            try
            {
                request = await JsonSerializer.DeserializeAsync<LoginRequest>(context.Request.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            }
            catch (JsonException)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = "Invalid login request." });
                return;
            }
            if (request is null || !FixedEquals(request.Pin ?? "", _pin))
            {
                var count = attempt.Count + 1;
                _loginAttempts[key] = count >= 5 ? new LoginAttempt(0, now.AddMinutes(1)) : new LoginAttempt(count, attempt.BlockedUntil);
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new { error = "Incorrect PIN" });
                return;
            }
            _loginAttempts.TryRemove(key, out _);
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            _sessions[token] = now.AddHours(12);
            context.Response.Cookies.Append(SessionCookie, token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Secure = context.Request.IsHttps,
                Path = "/",
                Expires = DateTimeOffset.UtcNow.AddHours(12)
            });
            await context.Response.WriteAsJsonAsync(new { success = true });
        });
        _app.MapGet("/api/servers", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            await context.Response.WriteAsJsonAsync(_host.GetWebServerState());
        });
        _app.MapPost("/api/servers/{id}/start", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            try
            {
                await _host.StartWebServerAsync(context.Request.RouteValues["id"]?.ToString() ?? "");
                await context.Response.WriteAsJsonAsync(new { success = true });
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            }
        });
        _app.MapPost("/api/servers/{id}/stop", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            try
            {
                await _host.StopWebServerAsync(context.Request.RouteValues["id"]?.ToString() ?? "");
                await context.Response.WriteAsJsonAsync(new { success = true });
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            }
        });
        _app.MapPost("/api/shutdown", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            await context.Response.WriteAsJsonAsync(new { success = true });
            _ = Task.Run(async () => { await Task.Delay(250); _host.ShutdownWebOnly(); });
        });
        _app.MapPost("/api/servers/{id}/command", async context =>
        {
            if (!IsAuthenticated(context)) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            CommandRequest? request;
            try
            {
                request = await JsonSerializer.DeserializeAsync<CommandRequest>(context.Request.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            }
            catch (JsonException)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = "Invalid command request." });
                return;
            }
            if (request is null || string.IsNullOrWhiteSpace(request.Command) || request.Command.Length > 512)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = "Enter a valid server command." });
                return;
            }
            try
            {
                await _host.SendWebServerCommandAsync(context.Request.RouteValues["id"]?.ToString() ?? "", request.Command);
                await context.Response.WriteAsJsonAsync(new { success = true });
            }
            catch (Exception ex)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            }
        });
    }

    private bool IsAuthenticated(HttpContext context)
    {
        if (!context.Request.Cookies.TryGetValue(SessionCookie, out var token) || !_sessions.TryGetValue(token, out var expiry))
            return false;
        if (expiry > DateTime.UtcNow)
            return true;
        _sessions.TryRemove(token, out _);
        return false;
    }

    private static bool IsPrivateIpv4(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes.Length == 4 &&
            (bytes[0] == 10 ||
             (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
             (bytes[0] == 192 && bytes[1] == 168) ||
             (bytes[0] == 169 && bytes[1] == 254));
    }

    private static bool FixedEquals(string left, string right)
    {
        var a = Encoding.UTF8.GetBytes(left);
        var b = Encoding.UTF8.GetBytes(right);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private sealed record LoginRequest(string? Pin);
    private sealed record CommandRequest(string Command);
    private sealed record LoginAttempt(int Count, DateTime BlockedUntil);

    private const string Page = """
<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>MISG Server Dashboard</title>
<style>:root{color-scheme:dark;font-family:Segoe UI,Arial,sans-serif;background:#0e1118;color:#f5f7fb}body{margin:0;padding:24px;max-width:900px;margin:auto}h1{font-size:28px}.panel{background:#171c27;border:1px solid #30394b;border-radius:14px;padding:18px;margin:14px 0}input,button{font:inherit;border-radius:8px;padding:11px;border:1px solid #3b465c;background:#222a39;color:white}button{cursor:pointer;background:#695cff;border:0;margin:4px}.muted{color:#aab5c8}.hidden{display:none}.status{color:#67d6a1}.server{display:flex;gap:12px;align-items:center;justify-content:space-between;flex-wrap:wrap}.warning{color:#ffd080;font-size:14px}</style></head><body>
<h1>MISG Server Dashboard</h1><p class="muted">Manage Minecraft servers on this device.</p><p class="warning">Use this dashboard only on a trusted local network. HTTP does not encrypt traffic.</p>
<section id="login" class="panel"><h2>Enter access PIN</h2><input id="pin" inputmode="numeric" maxlength="6" autocomplete="one-time-code" placeholder="6-digit PIN"><button id="connect">Connect</button><p id="loginError"></p></section>
<section id="dashboard" class="hidden"><div class="panel"><button id="refresh">Refresh</button><button id="shutdown">Stop Web Host</button><span id="notice" class="muted"></span></div><div id="servers"></div></section>
<script>
const byId=id=>document.getElementById(id);
async function api(path,options={}){const r=await fetch(path,{...options,headers:{'Content-Type':'application/json',...(options.headers||{})}});const d=await r.json().catch(()=>({}));if(!r.ok)throw Error(d.error||'Request failed');return d}
function element(tag,text,className){const node=document.createElement(tag);if(text!==undefined)node.textContent=text;if(className)node.className=className;return node}
async function login(){try{await api('/api/login',{method:'POST',body:JSON.stringify({pin:byId('pin').value})});byId('login').classList.add('hidden');byId('dashboard').classList.remove('hidden');await refresh()}catch(e){byId('loginError').textContent=e.message}}
async function refresh(){try{const list=await api('/api/servers');const root=byId('servers');root.replaceChildren();if(!list.length){root.append(element('div','No servers found. Create a server with MISG first.','panel'));return}for(const server of list){const panel=element('div',undefined,'panel');const row=element('div',undefined,'server');const info=element('div');info.append(element('h2',server.name),element('div',server.edition+' · '+server.version,'muted'),element('div',server.running?'RUNNING':'OFFLINE','status'));const toggle=element('button',server.running?'Stop':'Start');toggle.addEventListener('click',()=>action(server.id,server.running?'stop':'start'));row.append(info,toggle);const form=element('form');const input=element('input');input.placeholder='Server console command';input.maxLength=512;input.style.width='65%';const send=element('button','Send');form.append(input,send);form.addEventListener('submit',event=>command(event,server.id,input));panel.append(row,form);root.append(panel)}}catch(e){byId('notice').textContent=e.message}}
async function action(id,verb){try{await api('/api/servers/'+encodeURIComponent(id)+'/'+verb,{method:'POST'});await refresh()}catch(e){alert(e.message)}}
async function command(event,id,input){event.preventDefault();try{await api('/api/servers/'+encodeURIComponent(id)+'/command',{method:'POST',body:JSON.stringify({command:input.value})});input.value=''}catch(e){alert(e.message)}}
async function shutdown(){if(confirm('Stop the MISG Web Host on this PC?')){await api('/api/shutdown',{method:'POST'});document.body.replaceChildren(element('h1','Web Host stopped'),element('p','You can close this page.'))}}
byId('connect').addEventListener('click',login);byId('pin').addEventListener('keydown',event=>{if(event.key==='Enter')login()});byId('refresh').addEventListener('click',refresh);byId('shutdown').addEventListener('click',shutdown);
</script></body></html>
""";
}
