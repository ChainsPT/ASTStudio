using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ASTStudio.Models;

public static class StudioLocalization
{
    private static readonly ConditionalWeakTable<DependencyObject, string> ContentKeys = new();
    private static readonly ConditionalWeakTable<DependencyObject, string> TooltipKeys = new();
    private static bool _windowHookRegistered;

    public static string CurrentLanguage { get; private set; } = "pt-PT";
    public static bool IsEnglish => CurrentLanguage.StartsWith("en", StringComparison.OrdinalIgnoreCase);

    // Dicionario curado PT-PT (europeu acentuado) <-> EN (studio broadcast)
    private static readonly Dictionary<string, (string Pt, string En)> Entries = new(StringComparer.OrdinalIgnoreCase)
    {
        // Navegacao & Secoes Sidebar
        ["ESTUDIO"] = ("EST\u00DADIO", "STUDIO"),
        ["EM DIRETO"] = ("EM DIRETO", "ON AIR"),
        ["PRODUCAO"] = ("PRODU\u00C7\u00C3O", "PRODUCTION"),
        ["ANALISE"] = ("AN\u00C1LISE", "ANALYTICS"),
        ["SISTEMA"] = ("SISTEMA", "SYSTEM"),
        ["ESTADO DAS LIGACOES"] = ("ESTADO DAS LIGA\u00C7\u00D5ES", "CONNECTION STATUS"),

        ["Painel Live"] = ("\u25CF  Painel Live", "\u25CF  Live Control"),
        ["Audio & Media"] = ("\u266A  \u00C1udio & M\u00E9dia", "\u266A  Audio & Media"),
        ["Organizacao"] = ("\u2611  Organiza\u00E7\u00E3o", "\u2611  Planner"),
        ["Crescimento"] = ("\u2605  Crescimento & Bot", "\u2605  Growth & Bot"),
        ["Crescimento & Bot"] = ("\u2605  Crescimento & Bot", "\u2605  Growth & Bot"),
        ["Redes Sociais"] = ("\u25C8  Redes Sociais", "\u25C8  Social Hub"),
        ["Relatorios"] = ("\u25A4  Relat\u00F3rios", "\u25A4  Reports"),
        ["Definicoes"] = ("\u2699  Defini\u00E7\u00F5es", "\u2699  Settings"),

        // Barra Compacta
        ["Live"] = ("Live", "Live"),
        ["Org"] = ("Org", "Plan"),
        ["Metas"] = ("Metas", "Goals"),
        ["Audio"] = ("\u00C1udio", "Audio"),
        ["Redes"] = ("Redes", "Social"),
        ["Config"] = ("Config", "Config"),

        // Barra de Titulo
        ["INICIAR SESSAO"] = ("INICIAR SESS\u00C3O", "START SESSION"),
        ["TERMINAR SESSAO"] = ("TERMINAR SESS\u00C3O", "END SESSION"),
        ["OFFLINE"] = ("OFFLINE", "OFFLINE"),
        ["GOING LIVE"] = ("GOING LIVE", "GOING LIVE"),
        ["OVERLAYS"] = ("OVERLAYS", "OVERLAYS"),
        ["REMOTE"] = ("REMOTE", "REMOTE"),
        ["COMPACTO"] = ("COMPACTO", "COMPACT"),
        ["NORMAL"] = ("NORMAL", "NORMAL"),
        ["Minimizar"] = ("Minimizar", "Minimize"),
        ["Maximizar / Restaurar"] = ("Maximizar / Restaurar", "Maximize / Restore"),
        ["Fechar"] = ("Fechar", "Close"),
        ["Enviar para a Bandeja do Sistema"] = ("Enviar para a Bandeja do Sistema", "Send to System Tray"),

        // Painel Live (Dashboard)
        ["Painel de Controlo em Direto"] = ("Painel de Controlo em Direto", "Live Broadcast Control"),
        ["Monitorizacao em tempo real (Twitch Helix + EventSub) e controlo OBS Studio."] =
            ("Monitoriza\u00E7\u00E3o em tempo real (Twitch Helix + EventSub), OBS Studio, \u00E1udio e automa\u00E7\u00E3o.",
             "Real-time monitoring (Twitch Helix + EventSub), OBS Studio, audio & automation."),
        ["Criar Clip"] = ("Criar Clip", "Create Clip"),
        ["Ligar OBS"] = ("Ligar OBS", "Connect OBS"),
        ["Desligar OBS"] = ("Desligar OBS", "Disconnect OBS"),

        // KPIs
        ["ESPECTADORES"] = ("ESPECTADORES", "VIEWERS"),
        ["SEGUIDORES"] = ("SEGUIDORES", "FOLLOWERS"),
        ["SUBS & GIFT SUBS"] = ("SUBS & GIFT SUBS", "SUBS & GIFT SUBS"),
        ["DOACOES (SE)"] = ("DOA\u00C7\u00D5ES (SE)", "DONATIONS (SE)"),
        ["+ Doacao"] = ("+ Doa\u00E7\u00E3o", "+ Donation"),
        ["StreamElements / Manual"] = ("StreamElements / Manual", "StreamElements / Manual"),

        // OBS Bar & Mixer
        ["OBS CENAS:"] = ("CENAS OBS:", "OBS SCENES:"),
        ["Clica em 'Ligar OBS' (WebSocket v5 em Ferramentas -> Definicoes do Servidor WebSocket)."] =
            ("Clica em 'Ligar OBS' (no OBS: Ferramentas \u2192 Defini\u00E7\u00F5es do Servidor WebSocket).",
             "Click 'Connect OBS' (in OBS: Tools \u2192 WebSocket Server Settings)."),
        ["PANICO / BRB"] = ("P\u00C2NICO / BRB", "PANIC / BRB"),
        ["SAIR DE BRB"] = ("SAIR DE BRB", "EXIT BRB"),
        ["OBS MIXER DE AUDIO (EM DIRETO)"] = ("MIXER DE \u00C1UDIO OBS (EM DIRETO)", "OBS AUDIO MIXER (LIVE)"),
        ["FONTES DA CENA ATUAL (MOSTRAR / ESCONDER)"] = ("FONTES DA CENA ATUAL (MOSTRAR / OCULTAR)", "CURRENT SCENE SOURCES (SHOW / HIDE)"),
        ["Atualizar"] = ("Atualizar", "Refresh"),
        ["Liga o OBS Studio para controlar o volume e Mute do Microfone, Audio do PC e Musica em direto."] =
            ("Liga o OBS Studio para controlar o volume e o sil\u00EAncio do Microfone, \u00C1udio do PC e M\u00FAsica em direto.",
             "Connect OBS Studio to control Microphone, Desktop Audio and Music levels live."),
        ["As fontes da cena ativa (Webcam, Jogo, Overlays) aparecem aqui para mostrar/esconder num clique."] =
            ("As fontes da cena ativa (Webcam, Jogo, Overlays) aparecem aqui para mostrar ou ocultar num clique.",
             "Active scene sources (Webcam, Game, Overlays) appear here for one-click toggling."),

        // Barra Agora a Tocar
        ["AGORA A TOCAR"] = ("AGORA A TOCAR", "NOW PLAYING"),
        ["Sem musica detetada"] = ("Sem m\u00FAsica detetada", "No music detected"),
        ["Abre Spotify, YouTube Music ou navegador"] = ("Abre Spotify, YouTube Music ou navegador", "Open Spotify, YouTube Music or browser"),
        ["Enviar p/ Chat"] = ("Enviar p/ Chat", "Send to Chat"),
        ["Soundboard"] = ("Soundboard", "Soundboard"),

        // Barra Acoes Rapidas Twitch
        ["TWITCH ACOES:"] = ("A\u00C7\u00D5ES TWITCH:", "TWITCH ACTIONS:"),
        ["Lento"] = ("Modo Lento", "Slow Mode"),
        ["So Seguidores"] = ("S\u00F3 Seguidores", "Followers Only"),
        ["So Emotes"] = ("S\u00F3 Emotes", "Emote Only"),
        ["Anuncio"] = ("An\u00FAncio", "Announce"),
        ["Shoutout"] = ("Shoutout", "Shoutout"),
        ["Raid"] = ("Raid", "Raid"),
        ["Sondagens & Previsoes"] = ("Sondagens & Previs\u00F5es", "Polls & Predictions"),
        ["Dispensar"] = ("Dispensar", "Dismiss"),

        // Dashboard Cards
        ["Curva de Audiencia (Tempo Real)"] = ("Curva de Audi\u00EAncia (Tempo Real)", "Audience Curve (Real-Time)"),
        ["A aguardar stream..."] = ("A aguardar transmiss\u00E3o...", "Waiting for stream..."),
        ["PRESETS DE STREAM (TITULO + JOGO + TAGS + CENA OBS)"] = ("PRESETS DE STREAM (T\u00CDTULO + JOGO + TAGS + CENA OBS)", "STREAM PRESETS (TITLE + GAME + TAGS + OBS SCENE)"),
        ["+ Guardar Preset"] = ("+ Guardar Preset", "+ Save Preset"),
        ["Informacao da Transmissao (Twitch Helix)"] = ("Informa\u00E7\u00E3o da Transmiss\u00E3o (Twitch Helix)", "Broadcast Info (Twitch Helix)"),
        ["TITULO DA STREAM"] = ("T\u00CDTULO DA TRANSMISS\u00C3O", "STREAM TITLE"),
        ["CATEGORIA / JOGO"] = ("CATEGORIA / JOGO", "CATEGORY / GAME"),
        ["TAGS (SEPARADAS POR VIRGULA)"] = ("TAGS (SEPARADAS POR V\u00CDRGULA)", "TAGS (COMMA-SEPARATED)"),
        ["Aplicar na Twitch"] = ("Aplicar na Twitch", "Apply to Twitch"),
        ["Guardar Local"] = ("Guardar Local", "Save Locally"),
        ["Copiar Going Live"] = ("Copiar Going Live", "Copy Going Live"),
        ["Discord"] = ("Discord", "Discord"),
        ["Prontidao Pre-Live"] = ("Prontid\u00E3o Pr\u00E9-Live", "Pre-Live Readiness"),
        ["Feed de Eventos (EventSub)"] = ("Feed de Eventos (EventSub)", "Live Activity Feed (EventSub)"),
        ["Liga a conta Twitch em Definicoes para receber eventos ao vivo."] =
            ("Liga a conta Twitch em Defini\u00E7\u00F5es para receber eventos em tempo real.",
             "Connect your Twitch account in Settings to receive real-time events."),
        ["Limpar"] = ("Limpar", "Clear"),
        ["Marcadores de Edicao (Timestamps)"] = ("Marcadores de Edi\u00E7\u00E3o (Timestamps)", "Edit Markers (Timestamps)"),
        ["Sincroniza com a Twitch quando em direto e vai para o relatorio."] =
            ("Sincroniza com a Twitch quando est\u00E1s em direto e entra no relat\u00F3rio final.",
             "Syncs with Twitch while live and exports to your post-stream report."),
        ["+ Marcar"] = ("+ Marcar", "+ Mark"),

        // Vista Organizacao (Planner)
        ["Organizacao & Planeamento"] = ("Organiza\u00E7\u00E3o & Planeamento", "Stream Planner & Notes"),
        ["Prepara a tua checklist pre-live, organiza o guiao da stream e guarda notas ou ideias de conteudo."] =
            ("Prepara a tua checklist pr\u00E9-live, organiza o gui\u00E3o da transmiss\u00E3o e guarda notas ou ideias de conte\u00FAdo.",
             "Prepare your pre-live checklist, organize your run of show, and capture stream notes or content ideas."),
        ["Checklist Pre-Live"] = ("Checklist Pr\u00E9-Live", "Pre-Live Checklist"),
        ["Reset"] = ("Repor", "Reset"),
        ["Guiao / Run of Show"] = ("Gui\u00E3o / Run of Show", "Run of Show / Script"),
        ["+ Bloco"] = ("+ Bloco", "+ Segment"),
        ["Notas Rapidas da Live"] = ("Notas R\u00E1pidas da Live", "Quick Stream Notes"),
        ["Banco de Ideias (Videos/Clips)"] = ("Banco de Ideias (V\u00EDdeos / Clips)", "Content Ideas (Videos / Clips)"),

        // Vista Crescimento & Bot
        ["Crescimento, Patrocinios & Horario"] = ("Crescimento, Patroc\u00EDnios & Bot", "Growth, Sponsors & Chat Bot"),
        ["Acompanha metas em tempo real, briefings de patrocinadores com cronometro e gera o teu cartao PNG de horario semanal."] =
            ("Acompanha metas em tempo real, briefings de patrocinadores com cron\u00F3metro, hor\u00E1rio PNG e timers autom\u00E1ticos no chat.",
             "Track real-time goals, sponsor briefings with timer, weekly schedule PNG cards, and automated Twitch chat timers."),
        ["Tudo"] = ("Tudo", "All"),
        ["Patrocinadores"] = ("Patrocinadores", "Sponsors"),
        ["Horario PNG"] = ("Hor\u00E1rio PNG", "Schedule PNG"),
        ["Timers Chat"] = ("Timers Chat", "Chat Timers"),
        ["Metas do Canal (Sincronizacao em Tempo Real)"] = ("Metas do Canal (Tempo Real)", "Channel Goals (Real-Time)"),
        ["+ Criar Meta"] = ("+ Criar Meta", "+ Add Goal"),
        ["Subs"] = ("Subs", "Subs"),
        ["Follows"] = ("Seguidores", "Follows"),
        ["Doacoes"] = ("Doa\u00E7\u00F5es", "Donations"),
        ["Patrocinadores & Briefings (com Cronometro)"] = ("Patrocinadores & Briefings (Cron\u00F3metro)", "Sponsors & Briefings (Timer)"),
        ["+ Briefing"] = ("+ Briefing", "+ Add Brief"),
        ["Horario Semanal de Streams (Cartao PNG 1280x720)"] = ("Hor\u00E1rio Semanal de Streams (Cart\u00E3o PNG 1280\u00D7720)", "Weekly Stream Schedule (PNG Card 1280\u00D7720)"),
        ["Ativa os dias com live, define hora e jogo/tema e gera a imagem pronta a partilhar."] =
            ("Ativa os dias com live, define a hora e o jogo/tema e gera a imagem pronta a partilhar.",
             "Enable stream days, set times and games/topics, and generate a share-ready schedule graphic."),
        ["Guardar"] = ("Guardar", "Save"),
        ["Gerar PNG 16:9"] = ("Gerar PNG 16:9", "Generate PNG 16:9"),
        ["Copiar PNG"] = ("Copiar PNG", "Copy PNG"),
        ["Pasta"] = ("Pasta", "Folder"),
        ["SUBTITULO DO CARTAO (OPCIONAL):"] = ("SUBT\u00CDTULO DO CART\u00C3O (OPCIONAL):", "CARD SUBTITLE (OPTIONAL):"),
        ["Timers Automaticos no Chat da Twitch (Bot Integrado)"] = ("Timers Autom\u00E1ticos no Chat da Twitch (Bot Integrado)", "Automated Twitch Chat Timers (Built-in Bot)"),
        ["Envia anuncios destacados periodicos no chat da Twitch (Discord, redes, patrocinador) sem bots externos."] =
            ("Envia an\u00FAncios destacados peri\u00F3dicos no chat da Twitch (Discord, redes, patrocinador) sem bots externos.",
             "Sends periodic highlighted announcements to Twitch chat (Discord, socials, sponsors) with no external bots."),
        ["+ Criar Timer"] = ("+ Criar Timer", "+ Add Timer"),
        ["COR:"] = ("COR:", "COLOR:"),
        ["Roxo"] = ("Roxo", "Purple"),
        ["Azul"] = ("Azul", "Blue"),
        ["Verde"] = ("Verde", "Green"),
        ["Laranja"] = ("Laranja", "Orange"),
        ["Enviar apenas quando em direto"] = ("Enviar apenas quando em direto", "Send only while live"),

        // Vista Audio & Media
        ["Audio & Media de Estudio"] = ("\u00C1udio & M\u00E9dia de Est\u00FAdio", "Studio Audio & Media"),
        ["Controla a musica nativa do Windows (Spotify, YouTube Music, Apple Music) e dispara efeitos no teu Soundboard."] =
            ("Controla a m\u00FAsica nativa do Windows (Spotify, YouTube Music, Apple Music) e dispara efeitos no teu Soundboard.",
             "Control native Windows media (Spotify, YouTube Music, Apple Music) and trigger custom Soundboard effects."),
        ["A aguardar sessao media do Windows..."] = ("A aguardar sess\u00E3o m\u00E9dia do Windows...", "Waiting for Windows media session..."),
        ["Nenhuma musica ativa"] = ("Nenhuma m\u00FAsica ativa", "No active track"),
        ["Inicia musica no Spotify, YouTube Music, Apple Music ou navegador."] =
            ("Inicia m\u00FAsica no Spotify, YouTube Music, Apple Music ou navegador.",
             "Play music in Spotify, YouTube Music, Apple Music, or your browser."),
        ["Atualizar automaticamente NowPlaying.txt (para Fonte de Texto GDI+ no OBS)"] =
            ("Atualizar automaticamente NowPlaying.txt (para Fonte de Texto GDI+ no OBS)",
             "Automatically update NowPlaying.txt (for OBS Text GDI+ source)"),
        ["Enviar p/ Chat Twitch"] = ("Enviar p/ Chat Twitch", "Post to Twitch Chat"),
        ["Copiar Caminho .txt"] = ("Copiar Caminho .txt", "Copy .txt Path"),
        ["Overlay OBS"] = ("Overlay OBS", "OBS Overlay"),
        ["Soundboard de Estudio"] = ("Soundboard de Est\u00FAdio", "Studio Soundboard"),
        ["Atalhos globais: Ctrl+Alt+1 ate Ctrl+Alt+6 disparam os primeiros 6 botoes (tambem acessiveis no AST Remote)."] =
            ("Atalhos globais: Ctrl+Alt+1 at\u00E9 Ctrl+Alt+6 disparam os primeiros 6 bot\u00F5es (tamb\u00E9m dispon\u00EDveis no AST Remote).",
             "Global hotkeys: Ctrl+Alt+1 through Ctrl+Alt+6 trigger the first 6 pads (also available on AST Remote)."),
        ["+ Adicionar Som (.mp3/.wav)"] = ("+ Adicionar Som (.mp3/.wav)", "+ Add Sound (.mp3/.wav)"),
        ["PARAR TODOS"] = ("PARAR TODOS", "STOP ALL"),
        ["SAIDA DE AUDIO:"] = ("SA\u00CDDA DE \u00C1UDIO:", "AUDIO OUTPUT:"),
        ["VOLUME MASTER:"] = ("VOLUME MASTER:", "MASTER VOLUME:"),

        // Vista Redes Sociais
        ["HIBERNAR"] = ("HIBERNAR", "HIBERNATE"),
        ["BROWSER"] = ("BROWSER", "BROWSER"),
        ["Trocar Rede \u25BE"] = ("Trocar Rede \u25BE", "Switch Network \u25BE"),

        // Vista Relatorios
        ["Relatorios Pos-Stream"] = ("Relat\u00F3rios P\u00F3s-Stream", "Post-Stream Reports"),
        ["Historico de sessoes gravadas, exportacao visual HTML/CSV e envio rapido para o Discord."] =
            ("Hist\u00F3rico de sess\u00F5es gravadas, an\u00E1lise por jogo, exporta\u00E7\u00E3o HTML/CSV, cap\u00EDtulos YouTube e envio para o Discord.",
             "Recorded stream history, game analytics, HTML/CSV export, YouTube chapters, and Discord summaries."),
        ["Exportar CSV (Excel)"] = ("Exportar CSV (Excel)", "Export CSV (Excel)"),
        ["Pasta Relatorios"] = ("Pasta Relat\u00F3rios", "Reports Folder"),
        ["SESSOES REGISTADAS"] = ("SESS\u00D5ES REGISTADAS", "RECORDED SESSIONS"),
        ["HORAS EM DIRETO"] = ("HORAS EM DIRETO", "HOURS STREAMED"),
        ["TOTAL SUBS + GIFTS"] = ("TOTAL SUBS + GIFTS", "TOTAL SUBS + GIFTS"),
        ["TOTAL DOACOES (SE)"] = ("TOTAL DOA\u00C7\u00D5ES (SE)", "TOTAL DONATIONS (SE)"),
        ["Evolucao de Audiencia (Ultimas 12 Sessoes)"] = ("Evolu\u00E7\u00E3o de Audi\u00EAncia (\u00DAltimas 12 Sess\u00F5es)", "Audience Growth (Last 12 Sessions)"),
        ["Roxo: Pico  \u2022  Verde: Media"] = ("Roxo: Pico  \u2022  Verde: M\u00E9dia", "Purple: Peak  \u2022  Green: Avg"),
        ["Inteligencia de Conteudo \u2014 Desempenho por Jogo / Categoria"] = ("Intelig\u00EAncia de Conte\u00FAdo \u2014 Desempenho por Jogo / Categoria", "Content Intelligence \u2014 Performance by Game / Category"),
        ["Compara media de viewers, pico, follows por hora, subs e doacoes em cada jogo."] =
            ("Compara m\u00E9dia de espectadores, pico, seguidores/hora, subs e doa\u00E7\u00F5es por categoria.",
             "Compare average viewers, peak, followers/hour, subs, and donations across games."),
        ["Historico de Streams"] = ("Hist\u00F3rico de Streams", "Stream History"),

        // Vista Definicoes
        ["Definicoes do AST Studio"] = ("Defini\u00E7\u00F5es do AST Studio", "AST Studio Settings"),
        ["Liga a tua conta Twitch (Helix + EventSub), OBS Studio WebSocket v5 e StreamElements."] =
            ("Configura a conta Twitch (Helix + EventSub), OBS Studio WebSocket v5, StreamElements, c\u00F3pias de seguran\u00E7a e idioma.",
             "Configure Twitch (Helix + EventSub), OBS Studio WebSocket v5, StreamElements, backups, and language."),
        ["Canal & Discord"] = ("Canal & Discord", "Channel & Discord"),
        ["Sistema & Idioma"] = ("Sistema & Idioma", "System & Language"),
        ["Ligacao Twitch Live API & EventSub"] = ("Liga\u00E7\u00E3o Twitch Live API & EventSub", "Twitch Live API & EventSub"),
        ["Usa o Client ID de uma app na Twitch Dev Console com Redirect URL = http://localhost:3000 (nao precisa de Client Secret)."] =
            ("Usa o Client ID de uma app na Twitch Dev Console com Redirect URL = http://localhost:3000 (n\u00E3o precisa de Client Secret).",
             "Use the Client ID from a Twitch Dev Console app with Redirect URL = http://localhost:3000 (no Client Secret required)."),
        ["Ligar Conta Twitch (OAuth)"] = ("Ligar Conta Twitch (OAuth)", "Connect Twitch Account (OAuth)"),
        ["Desligar"] = ("Desligar", "Disconnect"),
        ["Nao autenticado"] = ("N\u00E3o autenticado", "Not connected"),
        ["OBS Studio (WebSocket v5)"] = ("OBS Studio (WebSocket v5)", "OBS Studio (WebSocket v5)"),
        ["No OBS Studio: menu Ferramentas -> Definicoes do Servidor WebSocket -> Ativar Servidor WebSocket."] =
            ("No OBS Studio: menu Ferramentas \u2192 Defini\u00E7\u00F5es do Servidor WebSocket \u2192 Ativar Servidor WebSocket.",
             "In OBS Studio: Tools \u2192 WebSocket Server Settings \u2192 Enable WebSocket Server."),
        ["PASSWORD DO SERVIDOR OBS (OPCIONAL)"] = ("PALAVRA-PASSE DO SERVIDOR OBS (OPCIONAL)", "OBS SERVER PASSWORD (OPTIONAL)"),
        ["Ligar / Testar OBS"] = ("Ligar / Testar OBS", "Connect / Test OBS"),
        ["OBS desligado"] = ("OBS desligado", "OBS disconnected"),
        ["Canal, Discord Webhook & StreamElements"] = ("Canal, Going Live & Discord Webhook", "Channel, Going Live & Discord Webhook"),
        ["NOME DO CANAL TWITCH"] = ("NOME DO CANAL TWITCH", "TWITCH CHANNEL NAME"),
        ["MODELO GOING LIVE (usa {titulo}, {jogo}, {link})"] = ("MODELO GOING LIVE (usa {titulo}, {jogo}, {link})", "GOING LIVE TEMPLATE (uses {titulo}, {jogo}, {link})"),
        ["Testar Webhook"] = ("Testar Webhook", "Test Webhook"),
        ["Exportar relatorio HTML automaticamente ao terminar a stream"] =
            ("Exportar relat\u00F3rio HTML automaticamente ao terminar a stream",
             "Automatically export HTML report when stream ends"),
        ["Enviar resumo do relatorio automaticamente para o Discord Webhook"] =
            ("Enviar resumo do relat\u00F3rio automaticamente para o Discord Webhook",
             "Automatically send post-stream summary to Discord Webhook"),
        ["StreamElements (Doacoes em Tempo Real)"] = ("StreamElements (Doa\u00E7\u00F5es em Tempo Real)", "StreamElements (Real-Time Donations)"),
        ["Abrir Painel SE"] = ("Abrir Painel SE", "Open SE Dashboard"),
        ["Na StreamElements: clica no teu perfil -> Show Secrets -> copia o JWT Token. O Channel ID e detetado automaticamente."] =
            ("Na StreamElements: clica no teu perfil \u2192 Show Secrets \u2192 copia o JWT Token. O Channel ID \u00E9 detetado automaticamente.",
             "In StreamElements: click your profile \u2192 Show Secrets \u2192 copy the JWT Token. Channel ID is detected automatically."),
        ["Ligar / Testar StreamElements"] = ("Ligar / Testar StreamElements", "Connect / Test StreamElements"),
        ["StreamElements desligada"] = ("StreamElements desligada", "StreamElements disconnected"),
        ["Sistema, Backup & Atualizacoes"] = ("Sistema, Idioma, Backup & Atualiza\u00E7\u00F5es", "System, Language, Backup & Updates"),
        ["IDIOMA DA INTERFACE / INTERFACE LANGUAGE"] = ("IDIOMA DA INTERFACE / INTERFACE LANGUAGE", "INTERFACE LANGUAGE / IDIOMA"),
        ["Iniciar AST Studio automaticamente com o Windows (minimizado na bandeja)"] =
            ("Iniciar AST Studio automaticamente com o Windows (minimizado na bandeja)",
             "Start AST Studio automatically with Windows (minimized to tray)"),
        ["Alertar automaticamente em caso de dropped frames ou CPU elevado no OBS"] =
            ("Alertar automaticamente em caso de dropped frames ou CPU elevado no OBS",
             "Automatically alert on OBS dropped frames or high CPU usage"),
        ["Limite CPU OBS (%):"] = ("Limite CPU OBS (%):", "OBS CPU Limit (%):"),
        ["COPIA DE SEGURANCA (DEFINICOES, CHECKLIST, PRESETS, METAS E RELATORIOS \u2014 SEM CACHE)"] =
            ("C\u00D3PIA DE SEGURAN\u00C7A (DEFINI\u00C7\u00D5ES, CHECKLIST, PRESETS, METAS E RELAT\u00D3RIOS \u2014 SEM CACHE)",
             "BACKUP & RESTORE (SETTINGS, CHECKLIST, PRESETS, GOALS & REPORTS \u2014 NO CACHE)"),
        ["Exportar Backup (.zip)"] = ("Exportar Backup (.zip)", "Export Backup (.zip)"),
        ["Restaurar Backup (.zip)"] = ("Restaurar Backup (.zip)", "Restore Backup (.zip)"),
        ["ATUALIZACOES (REPOSITORIO GITHUB \u2014 EX: ChainsPT/ASTStudio)"] =
            ("ATUALIZA\u00C7\u00D5ES (REPOSIT\u00D3RIO GITHUB \u2014 EX: ChainsPT/ASTStudio)",
             "UPDATES (GITHUB REPOSITORY \u2014 E.G. ChainsPT/ASTStudio)"),
        ["Verificar Atualizacoes"] = ("Verificar Atualiza\u00E7\u00F5es", "Check for Updates"),
        ["Transferir Nova Versao"] = ("Transferir Nova Vers\u00E3o", "Download New Version"),
        ["Guardar Definicoes"] = ("Guardar Defini\u00E7\u00F5es", "Save Settings"),
        ["Abrir Pasta de Dados"] = ("Abrir Pasta de Dados", "Open Data Folder"),

        // System Tray Menu
        ["Mostrar AST Studio"] = ("Mostrar AST Studio", "Show AST Studio"),
        ["Abrir Going Live Blaster"] = ("Abrir Going Live Blaster", "Open Going Live Blaster"),
        ["Criar Clip na Twitch"] = ("Criar Clip na Twitch", "Create Twitch Clip"),
        ["Registar Doacao Manual"] = ("Registar Doa\u00E7\u00E3o Manual", "Log Manual Donation"),
        ["Hibernar Redes Sociais (Poupar RAM)"] = ("Hibernar Redes Sociais (Poupar RAM)", "Hibernate Social Tabs (Save RAM)"),
        ["Sair do AST Studio"] = ("Sair do AST Studio", "Exit AST Studio"),

        // Janelas Secundarias (Overlays, Remote, Polls)
        ["MOTOR DE OVERLAYS LOCAIS (OBS BROWSER SOURCE)"] = ("MOTOR DE OVERLAYS LOCAIS (OBS BROWSER SOURCE)", "LOCAL OVERLAY ENGINE (OBS BROWSER SOURCE)"),
        ["Cola estes URLs como 'Fonte de Navegador' no OBS Studio \u2014 0 lag, fundo transparente e sincronizacao local."] =
            ("Cola estes URLs como 'Fonte de Navegador' no OBS Studio \u2014 0 lag, fundo transparente e sincroniza\u00E7\u00E3o local.",
             "Paste these URLs as a 'Browser Source' in OBS Studio \u2014 zero lag, transparent background, local real-time sync."),
        ["ESTILO VISUAL:"] = ("ESTILO VISUAL:", "VISUAL THEME:"),
        ["Vidro"] = ("Vidro", "Glass"),
        ["Testar Alerta no OBS"] = ("Testar Alerta no OBS", "Test OBS Alert"),
        ["Copiar URL"] = ("Copiar URL", "Copy URL"),
        ["Abrir"] = ("Abrir", "Open"),
        ["AST REMOTE \u2014 STREAM DECK NO TELEMOVEL"] = ("AST REMOTE \u2014 STREAM DECK NO TELEM\u00D3VEL", "AST REMOTE \u2014 MOBILE STREAM DECK"),
        ["Le o QR Code com o telemovel ligado ao mesmo Wi-Fi (sem instalar apps)."] =
            ("L\u00EA o QR Code com o telem\u00F3vel ligado ao mesmo Wi-Fi (sem instalar aplica\u00E7\u00F5es).",
             "Scan the QR Code with your phone on the same Wi-Fi network (no app required)."),
        ["ENDERECO IP DA REDE LOCAL (WI-FI / ETHERNET)"] = ("ENDERE\u00C7O IP DA REDE LOCAL (WI-FI / ETHERNET)", "LOCAL NETWORK IP ADDRESS (WI-FI / ETHERNET)"),
        ["PORTA"] = ("PORTA", "PORT"),
        ["PIN DE SEGURANCA (6 DIGITOS)"] = ("PIN DE SEGURAN\u00C7A (6 D\u00CDGITOS)", "SECURITY PIN (6 DIGITS)"),
        ["Novo"] = ("Novo", "New"),
        ["Aplicar Porta / Reiniciar Servidor"] = ("Aplicar Porta / Reiniciar Servidor", "Apply Port / Restart Server"),
        ["LINK DIRETO (COM PIN EMBUTIDO)"] = ("LINK DIRETO (COM PIN EMBUTIDO)", "DIRECT LINK (WITH EMBEDDED PIN)"),
        ["Copiar Link"] = ("Copiar Link", "Copy Link"),
        ["Testar neste PC"] = ("Testar neste PC", "Test on this PC"),
        ["SONDAGENS (POLLS) & PREVISOES (PREDICTIONS)"] = ("SONDAGENS (POLLS) & PREVIS\u00D5ES (PREDICTIONS)", "TWITCH POLLS & PREDICTIONS"),
        ["Cria, acompanha votos/pontos em tempo real e encerra diretamente pela Twitch Helix API."] =
            ("Cria, acompanha votos/pontos em tempo real e encerra diretamente pela Twitch Helix API.",
             "Create, track live votes/points, and resolve polls or predictions via Twitch Helix API."),
        ["SONDAGEM (POLL)"] = ("SONDAGEM (POLL)", "POLL"),
        ["PREVISAO (PREDICTION)"] = ("PREVIS\u00C3O (PREDICTION)", "PREDICTION"),
        ["Lancar Sondagem"] = ("Lan\u00E7ar Sondagem", "Start Poll"),
        ["Lancar Previsao"] = ("Lan\u00E7ar Previs\u00E3o", "Start Prediction")
    };

    public static void Initialize(string language)
    {
        SetLanguage(language);
        if (!_windowHookRegistered)
        {
            _windowHookRegistered = true;
            EventManager.RegisterClassHandler(
                typeof(Window),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler((s, _) =>
                {
                    if (s is Window w)
                        ApplyToObjectTree(w);
                }));
        }
    }

    public static void SetLanguage(string? language)
    {
        CurrentLanguage = !string.IsNullOrWhiteSpace(language) &&
                          language.StartsWith("en", StringComparison.OrdinalIgnoreCase)
            ? "en-US"
            : "pt-PT";
    }

    public static string Pick(string ptPt, string enUs) => IsEnglish ? enUs : ptPt;

    public static string TranslateText(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return input;

        string trimmed = input.Trim();
        if (Entries.TryGetValue(trimmed, out var direct))
            return IsEnglish ? direct.En : direct.Pt;

        string norm = NormalizeKey(trimmed);
        if (Entries.TryGetValue(norm, out var normalized))
            return IsEnglish ? normalized.En : normalized.Pt;

        return input;
    }

    public static void ApplyToObjectTree(DependencyObject? root)
    {
        if (root == null) return;

        TranslateSingleNode(root);

        if (root is FrameworkElement fe && fe.ContextMenu != null)
            ApplyToContextMenu(fe.ContextMenu);

        if (root is Visual || root is Visual3D)
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
                ApplyToObjectTree(VisualTreeHelper.GetChild(root, i));
        }

        foreach (var child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is DependencyObject dep)
                ApplyToObjectTree(dep);
        }
    }

    public static void ApplyToContextMenu(ContextMenu? menu)
    {
        if (menu == null) return;
        foreach (var item in menu.Items)
        {
            if (item is DependencyObject dep)
                ApplyToObjectTree(dep);
        }
    }

    private static void TranslateSingleNode(DependencyObject node)
    {
        if (node is TextBox || node is PasswordBox) return;

        if (node is TextBlock tb && !string.IsNullOrWhiteSpace(tb.Text))
        {
            string key = GetOrStoreKey(ContentKeys, tb, tb.Text);
            string translated = TranslateText(key);
            if (!string.Equals(tb.Text, translated, StringComparison.Ordinal))
                tb.Text = translated;
        }
        else if (node is HeaderedItemsControl hic && hic.Header is string hs && !string.IsNullOrWhiteSpace(hs))
        {
            string key = GetOrStoreKey(ContentKeys, hic, hs);
            string translated = TranslateText(key);
            if (!string.Equals(hs, translated, StringComparison.Ordinal))
                hic.Header = translated;
        }
        else if (node is ContentControl cc && cc.Content is string cs && !string.IsNullOrWhiteSpace(cs))
        {
            string key = GetOrStoreKey(ContentKeys, cc, cs);
            string translated = TranslateText(key);
            if (!string.Equals(cs, translated, StringComparison.Ordinal))
                cc.Content = translated;
        }

        if (node is FrameworkElement fe && fe.ToolTip is string tip && !string.IsNullOrWhiteSpace(tip))
        {
            string tipKey = GetOrStoreKey(TooltipKeys, fe, tip);
            string translatedTip = TranslateText(tipKey);
            if (!string.Equals(tip, translatedTip, StringComparison.Ordinal))
                fe.ToolTip = translatedTip;
        }
    }

    private static string GetOrStoreKey(ConditionalWeakTable<DependencyObject, string> table, DependencyObject obj, string currentText)
    {
        if (table.TryGetValue(obj, out var stored))
            return stored;

        string clean = currentText.Trim();
        // Apenas memoriza se for uma chave reconhecida no dicionario
        if (Entries.ContainsKey(clean) || Entries.ContainsKey(NormalizeKey(clean)))
        {
            table.AddOrUpdate(obj, clean);
            return clean;
        }
        return clean;
    }

    private static string NormalizeKey(string text)
    {
        string formD = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (char c in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC).Trim();
    }
}
