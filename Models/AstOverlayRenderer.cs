using System;
using System.Collections.Generic;
using System.Text.Json;

namespace ASTStudio.Models;

public static class AstOverlayRenderer
{
    public static (int StatusCode, string ContentType, string Body)? TryHandleRoute(
        string path,
        Dictionary<string, string> query,
        Func<object> getOverlayData)
    {
        if (path.Equals("/api/overlays/data", StringComparison.OrdinalIgnoreCase))
        {
            string json = JsonSerializer.Serialize(getOverlayData());
            return (200, "application/json; charset=utf-8", json);
        }

        if (path.Equals("/overlay/goal", StringComparison.OrdinalIgnoreCase))
            return (200, "text/html; charset=utf-8", GoalOverlayHtml);

        if (path.Equals("/overlay/events", StringComparison.OrdinalIgnoreCase))
            return (200, "text/html; charset=utf-8", EventsOverlayHtml);

        if (path.Equals("/overlay/sponsor", StringComparison.OrdinalIgnoreCase))
            return (200, "text/html; charset=utf-8", SponsorOverlayHtml);

        if (path.Equals("/overlay/alerts", StringComparison.OrdinalIgnoreCase))
            return (200, "text/html; charset=utf-8", AlertsOverlayHtml);

        if (path.Equals("/overlay/nowplaying", StringComparison.OrdinalIgnoreCase))
            return (200, "text/html; charset=utf-8", NowPlayingOverlayHtml);

        return null;
    }

    private const string SharedThemeCss = """
        :root {
          --bg: rgba(15, 18, 26, 0.92);
          --border: rgba(145, 70, 255, 0.55);
          --purple: #9146FF;
          --purple2: #A970FF;
          --green: #10B981;
          --amber: #F59E0B;
          --blue: #38BDF8;
          --pink: #EC4899;
          --text: #F1F5F9;
          --muted: #94A3B8;
        }
        body.theme-glass { --bg: rgba(15, 18, 26, 0.58); --border: rgba(255, 255, 255, 0.22); }
        body.theme-minimal { --bg: rgba(11, 13, 18, 0.72); --border: rgba(148, 163, 184, 0.28); }
        * { box-sizing: border-box; }
        html, body {
          margin: 0; padding: 0; background: transparent !important; overflow: hidden;
          font-family: 'Segoe UI', system-ui, -apple-system, sans-serif; color: var(--text);
        }
        """;

    private const string GoalOverlayHtml = $$"""
<!DOCTYPE html>
<html lang="pt-PT">
<head>
  <meta charset="utf-8" />
  <title>AST Overlay — Meta</title>
  <style>
    {{SharedThemeCss}}
    .wrap { padding: 10px; width: 100vw; }
    .card {
      background: var(--bg); border: 1.5px solid var(--border); border-radius: 14px;
      padding: 12px 16px; backdrop-filter: blur(10px);
      box-shadow: 0 10px 28px rgba(0,0,0,0.45);
    }
    .top { display: flex; justify-content: space-between; align-items: baseline; margin-bottom: 8px; gap: 12px; }
    .title { font-size: 15px; font-weight: 800; letter-spacing: .02em; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .nums { font-family: Consolas, monospace; font-size: 14px; font-weight: 700; color: var(--purple2); flex-shrink: 0; }
    .track { height: 14px; background: rgba(255,255,255,0.09); border-radius: 999px; overflow: hidden; position: relative; }
    .fill {
      height: 100%; width: 0%; border-radius: 999px;
      background: linear-gradient(90deg, var(--purple), var(--green));
      transition: width .7s cubic-bezier(.22,1,.36,1);
      box-shadow: 0 0 14px rgba(145, 70, 255, 0.65);
    }
    .fill.follows { background: linear-gradient(90deg, #0284C7, #38BDF8); box-shadow: 0 0 14px rgba(56,189,248,.6); }
    .fill.donations { background: linear-gradient(90deg, #D97706, #FBBF24); box-shadow: 0 0 14px rgba(245,158,11,.6); }
  </style>
</head>
<body>
  <div class="wrap">
    <div class="card" id="box">
      <div class="top">
        <div class="title" id="gTitle">Meta do Canal</div>
        <div class="nums" id="gNums">0 / 50 (0%)</div>
      </div>
      <div class="track"><div class="fill" id="gFill"></div></div>
    </div>
  </div>
  <script>
    const q = new URLSearchParams(location.search);
    document.body.classList.add('theme-' + (q.get('theme') || 'dark'));
    const idx = parseInt(q.get('index') || '0', 10) || 0;
    const typeFilter = (q.get('type') || '').toLowerCase();

    async function tick() {
      try {
        const r = await fetch('/api/overlays/data');
        const d = await r.json();
        const goals = d.goals || [];
        let g = typeFilter ? goals.find(x => (x.metricType || '').toLowerCase() === typeFilter) : goals[idx];
        if (!g && goals.length) g = goals[0];
        if (!g) return;

        const target = Math.max(1, Number(g.targetValue) || 1);
        const cur = Math.max(0, Number(g.currentValue) || 0);
        const pct = Math.min(100, (cur / target) * 100);
        const isDon = (g.metricType || '').toLowerCase() === 'donations';

        document.getElementById('gTitle').textContent = g.title || 'Meta do Canal';
        document.getElementById('gNums').textContent = isDon
          ? `${cur.toFixed(2)} / ${target.toFixed(2)} ${d.currency || 'EUR'} (${Math.round(pct)}%)`
          : `${Math.round(cur)} / ${Math.round(target)} (${Math.round(pct)}%)`;

        const fill = document.getElementById('gFill');
        fill.style.width = pct.toFixed(1) + '%';
        fill.className = 'fill ' + (g.metricType || '').toLowerCase();
      } catch (e) {}
    }
    tick();
    setInterval(tick, 1500);
  </script>
</body>
</html>
""";

    private const string EventsOverlayHtml = $$"""
<!DOCTYPE html>
<html lang="pt-PT">
<head>
  <meta charset="utf-8" />
  <title>AST Overlay — Ultimos Eventos</title>
  <style>
    {{SharedThemeCss}}
    .wrap { padding: 8px; width: 100vw; }
    .bar {
      display: grid; grid-template-columns: repeat(4, 1fr); gap: 8px;
      background: var(--bg); border: 1.5px solid var(--border); border-radius: 12px;
      padding: 8px 12px; backdrop-filter: blur(10px);
      box-shadow: 0 8px 24px rgba(0,0,0,0.45);
    }
    .slot { display: flex; flex-direction: column; min-width: 0; border-right: 1px solid rgba(255,255,255,0.08); padding-right: 8px; }
    .slot:last-child { border-right: none; padding-right: 0; }
    .lbl { font-family: Consolas, monospace; font-size: 10px; font-weight: 800; letter-spacing: .07em; text-transform: uppercase; }
    .val { font-size: 13.5px; font-weight: 700; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; margin-top: 2px; }
    .c-follow { color: var(--blue); } .c-sub { color: var(--green); } .c-don { color: var(--amber); } .c-raid { color: var(--pink); }
  </style>
</head>
<body>
  <div class="wrap">
    <div class="bar">
      <div class="slot"><div class="lbl c-follow">Ultimo Follow</div><div class="val" id="vFollow">—</div></div>
      <div class="slot"><div class="lbl c-sub">Ultima Sub / Gift</div><div class="val" id="vSub">—</div></div>
      <div class="slot"><div class="lbl c-don">Ultima Doacao</div><div class="val" id="vDon">—</div></div>
      <div class="slot"><div class="lbl c-raid">Ultimo Raid / Bits</div><div class="val" id="vOther">—</div></div>
    </div>
  </div>
  <script>
    const q = new URLSearchParams(location.search);
    document.body.classList.add('theme-' + (q.get('theme') || 'dark'));

    async function tick() {
      try {
        const r = await fetch('/api/overlays/data');
        const d = await r.json();
        const L = d.latest || {};
        document.getElementById('vFollow').textContent = L.follow || 'A aguardar...';
        document.getElementById('vSub').textContent = L.sub || 'A aguardar...';
        document.getElementById('vDon').textContent = L.donation || 'A aguardar...';
        document.getElementById('vOther').textContent = L.raidOrBits || 'A aguardar...';
      } catch (e) {}
    }
    tick();
    setInterval(tick, 1500);
  </script>
</body>
</html>
""";

    private const string SponsorOverlayHtml = $$"""
<!DOCTYPE html>
<html lang="pt-PT">
<head>
  <meta charset="utf-8" />
  <title>AST Overlay — Patrocinador</title>
  <style>
    {{SharedThemeCss}}
    .wrap { padding: 12px; width: 100vw; }
    .card {
      background: var(--bg); border: 1.5px solid var(--amber); border-radius: 14px;
      padding: 14px 18px; backdrop-filter: blur(10px);
      box-shadow: 0 12px 32px rgba(0,0,0,0.55);
      opacity: 0; transform: translateY(18px) scale(0.98);
      transition: opacity .4s ease, transform .4s cubic-bezier(.22,1,.36,1);
    }
    .card.show { opacity: 1; transform: translateY(0) scale(1); }
    .top { display: flex; justify-content: space-between; align-items: center; margin-bottom: 6px; }
    .tag { background: var(--amber); color: #0B0D12; font-family: Consolas, monospace; font-size: 10px; font-weight: 800; padding: 3px 8px; border-radius: 6px; letter-spacing: .06em; }
    .timer { font-family: Consolas, monospace; font-size: 14px; font-weight: 800; color: #FBBF24; }
    .brand { font-size: 19px; font-weight: 800; margin: 2px 0 4px; }
    .desc { font-size: 13px; color: #CBD5E1; line-height: 1.35; margin-bottom: 10px; }
    .track { height: 6px; background: rgba(255,255,255,0.1); border-radius: 999px; overflow: hidden; }
    .fill { height: 100%; background: linear-gradient(90deg, #F59E0B, #FDE047); width: 100%; transition: width .9s linear; }
  </style>
</head>
<body>
  <div class="wrap">
    <div class="card" id="spCard">
      <div class="top">
        <span class="tag">PATROCINADOR EM DESTAQUE</span>
        <span class="timer" id="spTimer">00:45</span>
      </div>
      <div class="brand" id="spBrand">Marca Parceira</div>
      <div class="desc" id="spDesc">Usa o link no chat para apoiar o canal!</div>
      <div class="track"><div class="fill" id="spFill"></div></div>
    </div>
  </div>
  <script>
    const q = new URLSearchParams(location.search);
    document.body.classList.add('theme-' + (q.get('theme') || 'dark'));
    const preview = q.get('preview') === '1';

    async function tick() {
      try {
        const r = await fetch('/api/overlays/data');
        const d = await r.json();
        const sp = d.activeSponsor;
        const card = document.getElementById('spCard');

        if (!sp && !preview) { card.classList.remove('show'); return; }

        const active = sp || { brand: 'Exemplo de Patrocinador', text: 'Este cartao aparece automaticamente quando inicias o cronometro de um patrocinador na aba Crescimento.', remaining: 45, total: 60 };
        const m = String(Math.floor(active.remaining / 60)).padStart(2, '0');
        const s = String(active.remaining % 60).padStart(2, '0');
        const pct = Math.max(0, Math.min(100, (active.remaining / Math.max(1, active.total)) * 100));

        document.getElementById('spBrand').textContent = active.brand;
        document.getElementById('spDesc').textContent = active.text || '';
        document.getElementById('spTimer').textContent = m + ':' + s;
        document.getElementById('spFill').style.width = pct + '%';
        card.classList.add('show');
      } catch (e) {}
    }
    tick();
    setInterval(tick, 1000);
  </script>
</body>
</html>
""";

    private const string AlertsOverlayHtml = $$"""
<!DOCTYPE html>
<html lang="pt-PT">
<head>
  <meta charset="utf-8" />
  <title>AST Overlay — Alertas</title>
  <style>
    {{SharedThemeCss}}
    .wrap { padding: 14px; width: 100vw; display: flex; justify-content: center; }
    .alert {
      width: 100%; max-width: 560px;
      background: var(--bg); border: 2px solid var(--purple); border-radius: 16px;
      padding: 16px 22px; text-align: center; backdrop-filter: blur(12px);
      box-shadow: 0 16px 40px rgba(0,0,0,0.6), 0 0 24px rgba(145,70,255,0.35);
      opacity: 0; transform: translateY(-20px) scale(0.92);
      transition: opacity .35s ease, transform .4s cubic-bezier(.22,1,.36,1);
    }
    .alert.show { opacity: 1; transform: translateY(0) scale(1); }
    .badge { display: inline-block; padding: 3px 10px; border-radius: 999px; font-family: Consolas, monospace; font-size: 11px; font-weight: 800; color: #0B0D12; letter-spacing: .08em; margin-bottom: 8px; }
    .user { font-size: 24px; font-weight: 900; letter-spacing: .01em; }
    .detail { font-size: 14.5px; color: #E2E8F0; margin-top: 4px; }
  </style>
</head>
<body>
  <div class="wrap">
    <div class="alert" id="alBox">
      <div class="badge" id="alBadge" style="background:#10B981">SUB</div>
      <div class="user" id="alUser">Apoiante</div>
      <div class="detail" id="alDetail">Obrigado pelo apoio!</div>
    </div>
  </div>
  <script>
    const q = new URLSearchParams(location.search);
    document.body.classList.add('theme-' + (q.get('theme') || 'dark'));
    const preview = q.get('preview') === '1';

    let lastSeq = -1;
    let hideTimer = null;

    function displayAlert(a, keepOpen) {
      const box = document.getElementById('alBox');
      const badge = document.getElementById('alBadge');
      badge.textContent = a.badge || 'ALERTA';
      badge.style.background = a.color || '#9146FF';
      box.style.borderColor = a.color || '#9146FF';
      document.getElementById('alUser').textContent = a.user || 'Comunidade';
      document.getElementById('alDetail').textContent = a.detail || '';
      box.classList.add('show');

      clearTimeout(hideTimer);
      if (!keepOpen) {
        hideTimer = setTimeout(() => box.classList.remove('show'), 6500);
      }
    }

    if (preview) {
      displayAlert({ badge: 'DOACAO', color: '#F59E0B', user: 'AST Viewer', detail: 'doou 5,00 EUR — "Grande stream!"' }, true);
    }

    async function tick() {
      try {
        const r = await fetch('/api/overlays/data');
        const d = await r.json();
        const al = d.lastAlert;
        if (!al) return;

        if (lastSeq === -1) { lastSeq = al.seq; return; }
        if (al.seq > lastSeq) {
          lastSeq = al.seq;
          displayAlert(al, false);
        }
      } catch (e) {}
    }
    tick();
    setInterval(tick, 1000);
  </script>
</body>
</html>
""";

    private const string NowPlayingOverlayHtml = $$"""
<!DOCTYPE html>
<html lang="pt-PT">
<head>
  <meta charset="utf-8" />
  <title>AST Overlay — Agora a Tocar</title>
  <style>
    {{SharedThemeCss}}
    .wrap { padding: 10px; width: 100vw; }
    .card {
      display: flex; align-items: center; gap: 14px;
      background: var(--bg); border: 1.5px solid var(--border); border-radius: 14px;
      padding: 10px 16px; backdrop-filter: blur(10px);
      box-shadow: 0 10px 28px rgba(0,0,0,0.45);
      opacity: 0; transform: translateX(-16px);
      transition: opacity .35s ease, transform .35s ease;
    }
    .card.show { opacity: 1; transform: translateX(0); }
    .disc {
      width: 46px; height: 46px; border-radius: 10px; flex-shrink: 0;
      background: linear-gradient(135deg, var(--purple), var(--green));
      display: flex; align-items: center; justify-content: center; font-size: 20px; font-weight: 800;
    }
    .info { min-width: 0; }
    .tag { font-family: Consolas, monospace; font-size: 9.5px; color: var(--green); font-weight: 800; letter-spacing: .08em; }
    .song { font-size: 15px; font-weight: 800; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .artist { font-size: 12.5px; color: var(--muted); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  </style>
</head>
<body>
  <div class="wrap">
    <div class="card" id="npCard">
      <div class="disc">♪</div>
      <div class="info">
        <div class="tag">AGORA A TOCAR</div>
        <div class="song" id="npSong">Sem musica ativa</div>
        <div class="artist" id="npArtist">AST Studio</div>
      </div>
    </div>
  </div>
  <script>
    const q = new URLSearchParams(location.search);
    document.body.classList.add('theme-' + (q.get('theme') || 'dark'));
    const preview = q.get('preview') === '1';

    async function tick() {
      try {
        const r = await fetch('/api/overlays/data');
        const d = await r.json();
        const np = d.nowPlaying;
        const card = document.getElementById('npCard');

        if ((!np || !np.isPlaying) && !preview) { card.classList.remove('show'); return; }

        const track = (np && np.isPlaying) ? np : { title: 'Synthwave Radio (Preview)', artist: 'AST Studio — Pack 5.4' };
        document.getElementById('npSong').textContent = track.title || '';
        document.getElementById('npArtist').textContent = track.artist || '';
        card.classList.add('show');
      } catch (e) {}
    }
    tick();
    setInterval(tick, 1500);
  </script>
</body>
</html>
""";
}
