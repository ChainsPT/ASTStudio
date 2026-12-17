using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ASTStudio.Models;

public sealed record RemoteActionResult(bool Ok, string Message);

public sealed class AstLocalServer : IDisposable
{
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;

    public bool IsRunning { get; private set; }
    public int Port { get; private set; } = 8787;
    public string Pin { get; set; } = "123456";

    public Func<Task<object>>? GetStateHandler { get; set; }
    public Func<string, string, Task<RemoteActionResult>>? ExecuteActionHandler { get; set; }
    public Func<string, Dictionary<string, string>, Task<(int StatusCode, string ContentType, string Body)?>>? CustomRouteHandler { get; set; }

    public (bool Ok, string Message) Start(int port, string pin)
    {
        Stop();
        Port = Math.Clamp(port, 1024, 65535);
        Pin = string.IsNullOrWhiteSpace(pin) ? GenerateRandomPin() : pin.Trim();

        try
        {
            _cts = new CancellationTokenSource();
            _listener = new TcpListener(IPAddress.Any, Port);
            _listener.Start();
            IsRunning = true;

            var ct = _cts.Token;
            _ = Task.Run(() => AcceptLoopAsync(ct), ct);
            return (true, $"AST Remote ativo na porta {Port}.");
        }
        catch (Exception ex)
        {
            IsRunning = false;
            return (false, $"Nao foi possivel iniciar o servidor na porta {Port}: {ex.Message}");
        }
    }

    public void Stop()
    {
        IsRunning = false;
        try { _cts?.Cancel(); } catch { }
        try { _listener?.Stop(); } catch { }
        _listener = null;
        _cts?.Dispose();
        _cts = null;
    }

    public static string GenerateRandomPin()
        => Random.Shared.Next(100000, 999999).ToString();

    public static List<string> GetLocalLanAddresses()
    {
        var result = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;

                string desc = (ni.Description + " " + ni.Name).ToLowerInvariant();
                if (desc.Contains("virtual") || desc.Contains("vmware") || desc.Contains("vbox") || desc.Contains("wsl") || desc.Contains("hyper-v"))
                    continue;

                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string ip = ua.Address.ToString();
                    if (ip.StartsWith("169.254.") || ip.StartsWith("127.")) continue;
                    if (!result.Contains(ip)) result.Add(ip);
                }
            }
        }
        catch { }

        if (result.Count == 0) result.Add("127.0.0.1");
        return result;
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener != null)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync(ct);
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch { }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                client.ReceiveTimeout = 5000;
                client.SendTimeout = 5000;
                using var stream = client.GetStream();

                var reqData = await ReadHttpRequestAsync(stream, ct);
                if (reqData == null) return;

                var (method, rawPath, body) = reqData.Value;
                var (path, query) = ParsePathAndQuery(rawPath);

                if (method == "OPTIONS")
                {
                    await WriteResponseAsync(stream, 204, "text/plain", "", ct);
                    return;
                }

                // Hook extensivel para Overlays Locais (Pack 5.2)
                if (CustomRouteHandler != null)
                {
                    var custom = await CustomRouteHandler(path, query);
                    if (custom.HasValue)
                    {
                        await WriteResponseAsync(stream, custom.Value.StatusCode, custom.Value.ContentType, custom.Value.Body, ct);
                        return;
                    }
                }

                if (path == "/" || path.Equals("/remote", StringComparison.OrdinalIgnoreCase))
                {
                    await WriteResponseAsync(stream, 200, "text/html; charset=utf-8", MobileRemoteHtml, ct);
                    return;
                }

                if (path.Equals("/api/state", StringComparison.OrdinalIgnoreCase))
                {
                    if (!IsPinValid(query))
                    {
                        await WriteJsonAsync(stream, 401, new { ok = false, error = "PIN invalido" }, ct);
                        return;
                    }

                    object state = GetStateHandler != null
                        ? await GetStateHandler()
                        : new { ok = true };
                    await WriteJsonAsync(stream, 200, state, ct);
                    return;
                }

                if (path.Equals("/api/action", StringComparison.OrdinalIgnoreCase) && method == "POST")
                {
                    if (!IsPinValid(query))
                    {
                        await WriteJsonAsync(stream, 401, new { ok = false, message = "PIN invalido" }, ct);
                        return;
                    }

                    string action = string.Empty;
                    string value = string.Empty;
                    try
                    {
                        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
                        if (doc.RootElement.TryGetProperty("action", out var a)) action = a.GetString() ?? "";
                        if (doc.RootElement.TryGetProperty("value", out var v)) value = v.GetString() ?? "";
                    }
                    catch { }

                    var res = ExecuteActionHandler != null
                        ? await ExecuteActionHandler(action, value)
                        : new RemoteActionResult(false, "Handler indisponivel.");

                    await WriteJsonAsync(stream, 200, new { ok = res.Ok, message = res.Message }, ct);
                    return;
                }

                await WriteResponseAsync(stream, 404, "text/plain; charset=utf-8", "AST Studio Local Server — Rota nao encontrada.", ct);
            }
            catch { }
        }
    }

    private bool IsPinValid(Dictionary<string, string> query)
        => query.TryGetValue("pin", out var provided) &&
           string.Equals(provided.Trim(), Pin, StringComparison.Ordinal);

    private static async Task<(string Method, string RawPath, string Body)?> ReadHttpRequestAsync(NetworkStream stream, CancellationToken ct)
    {
        var buffer = new byte[4096];
        using var ms = new MemoryStream();
        int headerEnd = -1;

        while (headerEnd < 0 && ms.Length < 32768)
        {
            int read = await stream.ReadAsync(buffer, ct);
            if (read <= 0) return null;
            ms.Write(buffer, 0, read);
            headerEnd = FindHeaderTerminator(ms.GetBuffer(), (int)ms.Length);
        }

        if (headerEnd < 0) return null;

        byte[] allBytes = ms.ToArray();
        string headerText = Encoding.UTF8.GetString(allBytes, 0, headerEnd);
        string[] lines = headerText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return null;

        string[] parts = lines[0].Split(' ');
        if (parts.Length < 2) return null;

        string method = parts[0].ToUpperInvariant();
        string rawPath = parts[1];

        int contentLength = 0;
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
            {
                int.TryParse(lines[i][15..].Trim(), out contentLength);
                break;
            }
        }

        int bodyStart = headerEnd + 4;
        int alreadyHave = allBytes.Length - bodyStart;
        string body = string.Empty;

        if (contentLength > 0 && contentLength < 65536)
        {
            using var bodyMs = new MemoryStream(contentLength);
            if (alreadyHave > 0)
                bodyMs.Write(allBytes, bodyStart, Math.Min(alreadyHave, contentLength));

            while (bodyMs.Length < contentLength)
            {
                int need = (int)Math.Min(buffer.Length, contentLength - bodyMs.Length);
                int r = await stream.ReadAsync(buffer.AsMemory(0, need), ct);
                if (r <= 0) break;
                bodyMs.Write(buffer, 0, r);
            }
            body = Encoding.UTF8.GetString(bodyMs.ToArray());
        }

        return (method, rawPath, body);
    }

    private static int FindHeaderTerminator(byte[] buf, int len)
    {
        for (int i = 0; i <= len - 4; i++)
        {
            if (buf[i] == 13 && buf[i + 1] == 10 && buf[i + 2] == 13 && buf[i + 3] == 10)
                return i;
        }
        return -1;
    }

    private static (string Path, Dictionary<string, string> Query) ParsePathAndQuery(string raw)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int qIdx = raw.IndexOf('?');
        if (qIdx < 0) return (raw, dict);

        string path = raw[..qIdx];
        string qs = raw[(qIdx + 1)..];
        foreach (var pair in qs.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = pair.IndexOf('=');
            if (eq > 0)
            {
                string k = Uri.UnescapeDataString(pair[..eq]);
                string v = Uri.UnescapeDataString(pair[(eq + 1)..]);
                dict[k] = v;
            }
        }
        return (path, dict);
    }

    private static Task WriteJsonAsync(NetworkStream stream, int code, object payload, CancellationToken ct)
        => WriteResponseAsync(stream, code, "application/json; charset=utf-8", JsonSerializer.Serialize(payload), ct);

    private static async Task WriteResponseAsync(NetworkStream stream, int code, string contentType, string body, CancellationToken ct)
    {
        string reason = code switch
        {
            200 => "OK",
            204 => "No Content",
            401 => "Unauthorized",
            404 => "Not Found",
            _ => "Error"
        };

        byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
        string header =
            $"HTTP/1.1 {code} {reason}\r\n" +
            $"Content-Type: {contentType}\r\n" +
            $"Content-Length: {bodyBytes.Length}\r\n" +
            "Access-Control-Allow-Origin: *\r\n" +
            "Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n" +
            "Access-Control-Allow-Headers: Content-Type\r\n" +
            "Cache-Control: no-store\r\n" +
            "Connection: close\r\n\r\n";

        byte[] headerBytes = Encoding.ASCII.GetBytes(header);
        await stream.WriteAsync(headerBytes, ct);
        if (bodyBytes.Length > 0)
            await stream.WriteAsync(bodyBytes, ct);
    }

    public void Dispose() => Stop();

    private const string MobileRemoteHtml = """
<!DOCTYPE html>
<html lang="pt-PT">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width,initial-scale=1,maximum-scale=1,user-scalable=no" />
  <meta name="theme-color" content="#0B0D12" />
  <title>AST Remote • Stream Deck</title>
  <style>
    :root { --bg:#0B0D12; --panel:#141925; --card:#1A2132; --border:#263047; --purple:#9146FF; --purple2:#A970FF; --green:#10B981; --red:#EF4444; --amber:#F59E0B; --text:#F1F5F9; --muted:#94A3B8; }
    * { box-sizing:border-box; -webkit-tap-highlight-color:transparent; user-select:none; }
    body { margin:0; background:var(--bg); color:var(--text); font-family:-apple-system,'Segoe UI',Roboto,sans-serif; padding:12px 12px 28px; }
    .top { display:flex; justify-content:space-between; align-items:center; background:var(--panel); border:1px solid var(--border); border-radius:12px; padding:10px 14px; margin-bottom:12px; }
    .brand { font-weight:800; font-size:15px; letter-spacing:.03em; }
    .brand span { color:var(--purple2); }
    .pill { display:flex; align-items:center; gap:6px; font-family:Consolas,monospace; font-size:12px; font-weight:700; padding:4px 10px; border-radius:999px; background:#1E2638; border:1px solid var(--border); }
    .pill.live { background:#3B1219; border-color:var(--red); color:#FCA5A5; }
    .dot { width:8px; height:8px; border-radius:50%; background:#64748B; }
    .pill.live .dot { background:var(--red); box-shadow:0 0 8px var(--red); }
    .kpis { display:grid; grid-template-columns:repeat(4,1fr); gap:8px; margin-bottom:12px; }
    .kpi { background:var(--panel); border:1px solid var(--border); border-radius:10px; padding:9px 8px; text-align:center; }
    .kpi .l { font-size:9.5px; color:var(--muted); text-transform:uppercase; letter-spacing:.05em; }
    .kpi .v { font-size:16px; font-weight:800; margin-top:3px; }
    .sec { font-size:11px; font-weight:700; color:var(--muted); text-transform:uppercase; letter-spacing:.08em; margin:14px 2px 7px; display:flex; justify-content:space-between; }
    .grid2 { display:grid; grid-template-columns:repeat(2,1fr); gap:9px; }
    .grid3 { display:grid; grid-template-columns:repeat(3,1fr); gap:9px; }
    .pad { background:var(--card); border:1.5px solid var(--border); border-radius:12px; color:var(--text); font-weight:700; font-size:13px; padding:15px 10px; text-align:center; cursor:pointer; display:flex; flex-direction:column; align-items:center; justify-content:center; gap:4px; min-height:66px; transition:transform .07s, background .12s; }
    .pad:active { transform:scale(0.96); }
    .pad .sub { font-size:10px; font-weight:500; color:var(--muted); }
    .pad.active { background:#2A1A4A; border-color:var(--purple); box-shadow:0 0 0 1px var(--purple); }
    .pad.live-on { background:#3B1219; border-color:var(--red); color:#FECACA; }
    .pad.green-on { background:#0F2E24; border-color:var(--green); color:#A7F3D0; }
    .pad.purple { background:var(--purple); border-color:var(--purple2); color:#fff; }
    .pad.amber { border-color:var(--amber); }
    .pad.danger { background:#2B1218; border-color:var(--red); color:#FCA5A5; }
    .feed { background:var(--panel); border:1px solid var(--border); border-radius:10px; padding:10px; }
    .ev { font-size:12px; padding:6px 0; border-bottom:1px solid #1E2638; display:flex; gap:8px; align-items:center; }
    .ev:last-child { border-bottom:none; }
    .badge { font-size:9.5px; font-weight:800; padding:2px 6px; border-radius:4px; color:#0B0D12; flex-shrink:0; }
    .toast { position:fixed; bottom:16px; left:50%; transform:translateX(-50%); background:#141925; border:1.5px solid var(--purple); color:#fff; padding:10px 16px; border-radius:999px; font-size:12.5px; font-weight:600; opacity:0; pointer-events:none; transition:opacity .2s; z-index:99; max-width:92%; text-align:center; box-shadow:0 8px 24px rgba(0,0,0,.5); }
    .toast.show { opacity:1; }
    #pinGate { position:fixed; inset:0; background:rgba(11,13,18,.97); display:none; align-items:center; justify-content:center; padding:20px; z-index:100; }
    .pinBox { background:var(--panel); border:1.5px solid var(--purple); border-radius:14px; padding:24px; width:100%; max-width:320px; text-align:center; }
    .pinBox input { width:100%; background:#0B0D12; border:1px solid var(--border); color:#fff; font-size:22px; text-align:center; letter-spacing:.25em; padding:10px; border-radius:8px; margin:14px 0; }
    .pinBox button { width:100%; background:var(--purple); color:#fff; border:none; border-radius:8px; padding:12px; font-size:14px; font-weight:700; cursor:pointer; }
  </style>
</head>
<body>
  <div id="pinGate">
    <div class="pinBox">
      <div class="brand">AST <span>REMOTE</span></div>
      <p style="color:var(--muted);font-size:12.5px">Introduz o PIN de 6 digitos visivel no AST Studio (ou le o QR Code).</p>
      <input id="pinInput" type="tel" maxlength="6" placeholder="000000" />
      <button onclick="savePin()">LIGAR CONSOLA</button>
    </div>
  </div>

  <div class="top">
    <div class="brand">AST <span>REMOTE</span></div>
    <div id="livePill" class="pill"><span class="dot"></span><span id="liveTxt">OFFLINE</span></div>
  </div>

  <div class="kpis">
    <div class="kpi"><div class="l">Viewers</div><div class="v" id="kView" style="color:var(--purple2)">0</div></div>
    <div class="kpi"><div class="l">Subs</div><div class="v" id="kSubs" style="color:var(--green)">0</div></div>
    <div class="kpi"><div class="l">Doacoes</div><div class="v" id="kDon" style="color:var(--amber)">0</div></div>
    <div class="kpi"><div class="l">OBS FPS</div><div class="v" id="kFps">--</div></div>
  </div>

  <div class="sec"><span>Cenas OBS Studio</span><span id="obsMeta">Desligado</span></div>
  <div id="scenesGrid" class="grid3">
    <div style="grid-column:1/-1;color:var(--muted);font-size:12px;padding:8px">Liga o OBS no AST Studio para ver as cenas aqui.</div>
  </div>

  <div class="sec"><span>Controlo OBS &amp; Sessao</span></div>
  <div class="grid2">
    <button id="btnObsStream" class="pad" onclick="act('obs_stream')">OBS STREAM<span class="sub">Iniciar / Parar</span></button>
    <button id="btnObsRec" class="pad" onclick="act('obs_record')">OBS GRAVAR<span class="sub">Iniciar / Parar</span></button>
    <button class="pad amber" onclick="act('obs_replay')">REPLAY BUFFER<span class="sub">Guardar ultimos seg.</span></button>
    <button id="btnSession" class="pad" onclick="toggleSession()">SESSAO AST<span class="sub">Relatorio automatico</span></button>
  </div>

  <div class="sec"><span>Acoes Rapidas Twitch</span></div>
  <div class="grid3">
    <button class="pad purple" onclick="addMarker()">+ MARCADOR<span class="sub">Timestamp</span></button>
    <button class="pad purple" onclick="act('clip')">CRIAR CLIP<span class="sub">Ultimos 30s</span></button>
    <button class="pad danger" onclick="act('panic_brb')">PANICO / BRB<span class="sub">Cena + Chat</span></button>
    <button class="pad" onclick="act('ad','30')">AD 30s<span class="sub">Anuncio</span></button>
    <button class="pad" onclick="act('ad','60')">AD 60s<span class="sub">Anuncio</span></button>
    <button class="pad" onclick="act('ad','90')">AD 90s<span class="sub">Anuncio</span></button>
    <button id="btnSlow" class="pad" onclick="act('chat_slow')">MODO LENTO<span class="sub">10s chat</span></button>
    <button id="btnFoll" class="pad" onclick="act('chat_followers')">SO SEGUIDORES<span class="sub">Chat</span></button>
    <button id="btnEmote" class="pad" onclick="act('chat_emote')">SO EMOTES<span class="sub">Chat</span></button>
  </div>

  <div class="sec"><span>Agora a Tocar</span><span id="npState">Musica</span></div>
  <div class="feed" style="margin-bottom:9px;display:flex;justify-content:space-between;align-items:center;gap:8px">
    <div style="min-width:0;font-size:12px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis" id="npTxt">Sem musica ativa</div>
    <div style="display:flex;gap:5px;flex-shrink:0">
      <button class="pad" style="min-height:36px;padding:6px 10px" onclick="act('media_prev')">⏮</button>
      <button class="pad purple" style="min-height:36px;padding:6px 12px" onclick="act('media_playpause')">⏯</button>
      <button class="pad" style="min-height:36px;padding:6px 10px" onclick="act('media_next')">⏭</button>
    </div>
  </div>

  <div class="sec"><span>Soundboard</span><span style="color:var(--red);cursor:pointer" onclick="act('sound_stop_all')">PARAR SONS</span></div>
  <div id="sbGrid" class="grid3"></div>

  <div class="sec"><span>Presets de Stream</span></div>
  <div id="presetsGrid" class="grid2"></div>

  <div class="sec"><span>Ultimos Eventos</span></div>
  <div id="feedBox" class="feed"><div style="color:var(--muted);font-size:12px">Sem eventos ainda.</div></div>

  <div id="toast" class="toast"></div>

  <script>
    const qp = new URLSearchParams(location.search);
    let pin = qp.get('pin') || localStorage.getItem('ast_remote_pin') || '';
    if (qp.get('pin')) localStorage.setItem('ast_remote_pin', pin);
    let sessionRunning = false;

    function showToast(msg) {
      const t = document.getElementById('toast');
      t.textContent = msg;
      t.classList.add('show');
      clearTimeout(window._tt);
      window._tt = setTimeout(() => t.classList.remove('show'), 2600);
    }

    function savePin() {
      pin = document.getElementById('pinInput').value.trim();
      localStorage.setItem('ast_remote_pin', pin);
      document.getElementById('pinGate').style.display = 'none';
      pollState();
    }

    async function act(action, value = '') {
      if (navigator.vibrate) navigator.vibrate(25);
      try {
        const r = await fetch('/api/action?pin=' + encodeURIComponent(pin), {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ action, value })
        });
        if (r.status === 401) { document.getElementById('pinGate').style.display = 'flex'; return; }
        const data = await r.json();
        showToast(data.message || (data.ok ? 'OK' : 'Erro'));
        setTimeout(pollState, 350);
      } catch (e) {
        showToast('Sem ligacao ao AST Studio');
      }
    }

    function addMarker() {
      const note = prompt('Nota do marcador (vazio = Momento Remote):', '');
      if (note === null) return;
      act('marker', note.trim() || 'Momento (AST Remote)');
    }

    function toggleSession() {
      if (sessionRunning && !confirm('Terminar a sessao e gerar o relatorio agora?')) return;
      act('toggle_session');
    }

    async function pollState() {
      if (!pin) { document.getElementById('pinGate').style.display = 'flex'; return; }
      try {
        const r = await fetch('/api/state?pin=' + encodeURIComponent(pin));
        if (r.status === 401) { document.getElementById('pinGate').style.display = 'flex'; return; }
        const s = await r.json();
        document.getElementById('pinGate').style.display = 'none';

        sessionRunning = !!s.isSessionRunning;
        const lp = document.getElementById('livePill');
        lp.className = 'pill' + (sessionRunning ? ' live' : '');
        document.getElementById('liveTxt').textContent = sessionRunning ? ('LIVE ' + s.uptime) : 'OFFLINE';

        document.getElementById('kView').textContent = s.viewers;
        document.getElementById('kSubs').textContent = s.subs;
        document.getElementById('kDon').textContent = s.donationsText;
        document.getElementById('kFps').textContent = s.obsConnected ? s.obsFps : '--';
        document.getElementById('obsMeta').textContent = s.obsConnected ? ('CPU ' + s.obsCpu + '% • Drop ' + s.obsDrop) : 'OBS Desligado';

        document.getElementById('btnObsStream').className = 'pad' + (s.obsStreaming ? ' live-on' : '');
        document.getElementById('btnObsRec').className = 'pad' + (s.obsRecording ? ' green-on' : '');
        document.getElementById('btnSession').className = 'pad' + (sessionRunning ? ' live-on' : '');
        document.getElementById('btnSlow').className = 'pad' + (s.chatSlow ? ' active' : '');
        document.getElementById('btnFoll').className = 'pad' + (s.chatFollowers ? ' active' : '');
        document.getElementById('btnEmote').className = 'pad' + (s.chatEmote ? ' active' : '');

        const sg = document.getElementById('scenesGrid');
        if (s.obsConnected && s.scenes && s.scenes.length) {
          sg.innerHTML = '';
          s.scenes.forEach(sc => {
            const b = document.createElement('button');
            b.className = 'pad' + (sc === s.currentScene ? ' active' : '');
            b.textContent = sc;
            b.onclick = () => act('obs_scene', sc);
            sg.appendChild(b);
          });
        }

        const np = s.nowPlaying || {};
        document.getElementById('npState').textContent = np.isPlaying ? 'A TOCAR' : 'PAUSA';
        document.getElementById('npTxt').textContent = np.title ? (np.title + (np.artist ? ' — ' + np.artist : '')) : 'Sem musica ativa';

        const sbg = document.getElementById('sbGrid');
        sbg.innerHTML = '';
        if (s.soundPads && s.soundPads.length) {
          s.soundPads.forEach(sp => {
            const b = document.createElement('button');
            b.className = 'pad';
            b.style.borderColor = sp.color || '#9146FF';
            b.textContent = sp.name;
            b.onclick = () => act('sound_play', sp.id);
            sbg.appendChild(b);
          });
        } else {
          sbg.innerHTML = '<div style="grid-column:1/-1;color:var(--muted);font-size:12px">Adiciona sons na aba Audio &amp; Media do AST Studio.</div>';
        }

        const pg = document.getElementById('presetsGrid');
        pg.innerHTML = '';
        if (s.presets && s.presets.length) {
          s.presets.forEach(p => {
            const b = document.createElement('button');
            b.className = 'pad';
            b.innerHTML = '<span>' + p.name + '</span><span class="sub">' + (p.category || '') + '</span>';
            b.onclick = () => act('preset', p.id);
            pg.appendChild(b);
          });
        } else {
          pg.innerHTML = '<div style="grid-column:1/-1;color:var(--muted);font-size:12px">Cria presets no Painel Live para aparecerem aqui.</div>';
        }

        const fb = document.getElementById('feedBox');
        if (s.events && s.events.length) {
          fb.innerHTML = s.events.map(e =>
            '<div class="ev"><span class="badge" style="background:' + e.color + '">' + e.badge + '</span><span><strong>' + e.user + '</strong> ' + e.detail + '</span></div>'
          ).join('');
        }
      } catch (e) {}
    }

    pollState();
    setInterval(pollState, 2000);
  </script>
</body>
</html>
""";
}
