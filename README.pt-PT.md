# AST Studio — Centro de Produção Tudo-em-Um para Streamers

[![Versão](https://img.shields.io/badge/Versão-v1.0.0-9146FF?style=for-the-badge)]([https://github.com/ChainsPT/ASTStudio/releases/latest](https://github.com/ChainsPT/ASTStudio/releases/latest))
[![Plataforma](https://img.shields.io/badge/Windows-10%20%2F%2011%20(x64)-0078D6?style=for-the-badge)](https://github.com/ChainsPT/ASTStudio/releases/latest)
[![Idiomas](https://img.shields.io/badge/Idiomas-PT--PT%20%7C%20EN-10B981?style=for-the-badge)](#)
[![Licença](https://img.shields.io/badge/Licença-MIT-64748B?style=for-the-badge)](LICENSE)

> **Idioma / Language:** **[PT-PT] Português (Portugal)** *(a ler agora)* | **[EN] [English Documentation (README.md)](README.md)**

O **AST Studio** é uma aplicação nativa para Windows concebida para concentrar **toda a operação de um streamer num único ecrã**: controlo em tempo real da **Twitch (Helix + EventSub)**, realização no **OBS Studio (WebSocket v5)**, doações em direto da **StreamElements**, **Stream Deck sem fios no telemóvel (QR Code)**, **Overlays locais sem atraso para o OBS**, **Soundboard**, deteção automática de música (**Agora a Tocar**), **Going Live Blaster**, **Timers automáticos no chat** e **Relatórios Pós-Stream com Inteligência de Conteúdo**.

Tudo corre localmente no teu PC — sem mensalidades, sem servidores intermédios e com total controlo sobre os teus dados.

---

## Índice

1. [Requisitos e Instalação](#1-requisitos-e-instalação)
2. [Conhecer a Interface e Navegação Rápida](#2-conhecer-a-interface-e-navegação-rápida)
3. [Configuração Inicial (Passo a Passo)](#3-configuração-inicial-passo-a-passo)
4. [Painel Live — Controlo em Direto](#4-painel-live--controlo-em-direto)
5. [AST Remote — Stream Deck no Telemóvel (QR Code)](#5-ast-remote--stream-deck-no-telemóvel-qr-code)
6. [Motor de Overlays Locais para o OBS Studio](#6-motor-de-overlays-locais-para-o-obs-studio)
7. [Áudio & Média — Agora a Tocar + Soundboard](#7-áudio--média--agora-a-tocar--soundboard)
8. [Organização & Going Live Blaster](#8-organização--going-live-blaster)
9. [Crescimento & Bot — Metas, Patrocínios, Horário PNG e Timers](#9-crescimento--bot--metas-patrocínios-horário-png-e-timers)
10. [Redes Sociais — Multi-Browser com Poupança de RAM](#10-redes-sociais--multi-browser-com-poupança-de-ram)
11. [Relatórios Pós-Stream & Inteligência de Conteúdo](#11-relatórios-pós-stream--inteligência-de-conteúdo)
12. [Sistema, Cópias de Segurança e Atualizações](#12-sistema-cópias-de-segurança-e-atualizações)
13. [Tabela Completa de Atalhos de Teclado](#13-tabela-completa-de-atalhos-de-teclado)
14. [Resolução Rápida de Problemas (FAQ)](#14-resolução-rápida-de-problemas-faq)

---

## 1. Requisitos e Instalação

* **Sistema Operativo:** Windows 10 (1903 ou superior) ou Windows 11 (64 bits).
* **OBS Studio:** Versão 28 ou superior *(inclui WebSocket v5 nativo)*.
* **WebView2 & .NET 10:** O runtime .NET já vem incluído; se faltar o WebView2 no Windows 10, o instalador transfere-o automaticamente.

**Instalação:**
1. Transfere **`ASTStudio-Setup-v1.0.0.exe`** em **[Releases](https://github.com/ChainsPT/ASTStudio/releases/latest)**.
2. Executa o instalador, escolhe **Português** ou **English** e conclui o assistente.
3. No primeiro arranque, autoriza o acesso no Windows Firewall para *Redes Privadas* (necessário apenas para o **AST Remote** no telemóvel).

---

## 2. Conhecer a Interface e Navegação Rápida

| Área | Separador | Função |
| :--- | :--- | :--- |
| **EM DIRETO** | **Painel Live** | KPIs, curva de audiência, OBS, Mixer, Fontes, Ações Twitch, Presets, EventSub e Marcadores. |
| **EM DIRETO** | **Áudio & Média** | Controlo nativo de música (*Spotify, YouTube Music, Apple Music*) e Soundboard. |
| **PRODUÇÃO** | **Organização** | Checklist Pré-Live, Guião (*Run of Show*), Notas rápidas e Banco de Ideias. |
| **PRODUÇÃO** | **Crescimento & Bot** | Metas em tempo real, Patrocinadores com cronómetro, Horário PNG e Timers no chat. |
| **PRODUÇÃO** | **Redes Sociais** | Browser embutido persistente (Twitch, X, Instagram, TikTok, YouTube Studio, Discord, SE). |
| **ANÁLISE** | **Relatórios** | Histórico, evolução, análise por jogo, CSV, HTML/PDF, Capítulos YouTube e Clips. |
| **SISTEMA** | **Definições** | Twitch OAuth, OBS, StreamElements, Discord Webhook, Idioma, Backup e Atualizações. |

**Atalhos na barra de título:** `INICIAR/TERMINAR SESSÃO`, `GOING LIVE`, `Pesquisar (Ctrl+K)`, `PT / EN`, `OVERLAYS`, `REMOTE`, `COMPACTO / NORMAL` (monitor vertical) e **Bandeja do Sistema** (*System Tray*).

---

## 3. Configuração Inicial (Passo a Passo)

1. **Twitch (Helix + EventSub):** Em **Definições -> Twitch**, abre a *Twitch Dev Console*, cria uma app com **OAuth Redirect URL** = `http://localhost:3000`, copia o **Client ID** (não precisa de *Client Secret*), cola no AST Studio e clica em **Ligar Conta Twitch (OAuth)**.
2. **OBS Studio (WebSocket v5):** No OBS, abre **Ferramentas -> Definições do Servidor WebSocket**, ativa o servidor na porta `4455`, copia a palavra-passe (se ativa) e clica em **Ligar / Testar OBS** no AST Studio.
3. **StreamElements:** Em **Definições -> StreamElements**, abre o painel da conta, ativa **Show Secrets**, copia o **JWT Token** *(nunca o mostres em stream)* e clica em **Ligar / Testar StreamElements**.
4. **Discord Webhook:** Cria um Webhook nas definições do teu canal Discord, cola o URL em **Definições -> Canal & Discord** e clica em **Testar Webhook**.

---

## 4. Painel Live — Controlo em Direto

* **KPIs em Tempo Real:** Espectadores (atual, pico e média), Seguidores, Subs + Gift Subs, Bits, Raids e Doações (StreamElements + botão **`+ Doação`** para entradas manuais MBWay/PayPal).
* **Controlo OBS, Mixer & Fontes:** Cenas num clique, FPS/CPU/Dropped Frames, `STREAM`, `REC`, `BUF` e `REPLAY` (`Ctrl+Shift+R`), Mixer de áudio sincronizado nos dois sentidos e mostrar/ocultar fontes da cena ativa.
* **Macro Pânico / BRB (`Ctrl+Shift+P`):** 1.º clique muda para a cena BRB, silencia o microfone, ativa *Só Emotes* e envia aviso no chat; 2.º clique (`SAIR DE BRB`) restaura a cena anterior, liga o microfone e reabre o chat (configurável no botão de roda dentada).
* **Ações Rápidas Twitch:** Anúncios (`30s/60s/90s`), `Modo Lento`, `Só Seguidores`, `Só Emotes`, `Anúncio` destacado, `Shoutout`, `Raid` e janela dedicada de **Sondagens & Previsões**.
* **Presets, EventSub, Marcadores & Clips:** Guarda conjuntos de *Título + Jogo + Tags + Cena OBS*, acompanha todos os eventos em direto, marca timestamps (`Ctrl+Shift+M`) e cria clips (`Ctrl+Shift+C`) guardados automaticamente em `Clips (N)`.

---

## 5. AST Remote — Stream Deck no Telemóvel (QR Code)

Clica em **`REMOTE`**, seleciona o IP da rede local (`192.168.x.x`) e lê o **QR Code** com o telemóvel no mesmo Wi-Fi (protegido por PIN de 6 dígitos, sem instalar apps). Controla cenas OBS, Stream/Rec/Replay, Marcadores, Clips, Pânico/BRB, Anúncios, Modos de Chat, Música, Soundboard e Presets.

---

## 6. Motor de Overlays Locais para o OBS Studio

Clica em **`OVERLAYS`**, escolhe o estilo (*Studio Dark*, *Vidro* ou *Minimal*) e cola o URL no OBS (**Fontes -> + -> Navegador**):

| Overlay | Rota | Dimensão OBS | Descrição |
| :--- | :--- | :---: | :--- |
| **Barra de Meta** | `/overlay/goal?theme=dark&index=0` | `600 x 90` | Sincroniza com a 1.ª meta (`index=1` para a 2.ª). |
| **Últimos Eventos** | `/overlay/events?theme=dark` | `920 x 70` | Último Follow, Sub/Gift, Doação e Raid/Bits. |
| **Patrocinador** | `/overlay/sponsor?theme=dark` | `540 x 175` | Visível apenas durante o cronómetro do briefing. |
| **Alertas Pop-up** | `/overlay/alerts?theme=dark` | `620 x 180` | Anima alertas em direto (inclui botão de teste). |
| **Agora a Tocar** | `/overlay/nowplaying?theme=dark` | `460 x 95` | Mostra a música ativa detetada no Windows. |

---

## 7. Áudio & Média — Agora a Tocar + Soundboard

* **Agora a Tocar:** Lê automaticamente **Spotify, YouTube Music, Apple Music, VLC ou navegador** (Windows SMTC), com controlos de reprodução, envio para o chat, Overlay OBS e exportação automática para `NowPlaying.txt`.
* **Soundboard:** Carrega `.mp3`, `.wav`, `.m4a` ou `.aiff`, escolhe o dispositivo de saída de áudio, ajusta o volume master/individual, usa `PARAR TODOS` e dispara os primeiros 6 pads por `Ctrl+Alt+1` a `Ctrl+Alt+6` ou pelo AST Remote.

---

## 8. Organização & Going Live Blaster

* **Organização:** Checklist Pré-Live (com progresso no Painel Live), Guião com durações e links, Notas automáticas e Banco de Ideias.
* **Going Live Blaster:** Gera banners PNG (*16:9* e *9:16*), envia diretamente para o Discord com imagem anexa e copia texto + imagem para as restantes redes.

---

## 9. Crescimento & Bot — Metas, Patrocínios, Horário PNG e Timers

Usa os filtros no topo (**Tudo · Metas · Patrocinadores · Horário PNG · Timers Chat**) para gerir metas em tempo real, briefings com cronómetro, cartão **Horário Semanal 1280x720 PNG** (copiar ou enviar para Discord) e **Timers automáticos** no chat da Twitch sem bots externos.

---

## 10. Redes Sociais — Multi-Browser com Poupança de RAM

Acede a *Twitch Studio, X, Instagram, TikTok, YouTube Studio, Discord* e *StreamElements* com login persistente, modo **Split** lado a lado e botão **`HIBERNAR`** para suspender separadores inativos e poupar RAM durante jogos.

---

## 11. Relatórios Pós-Stream & Inteligência de Conteúdo

* **Análise por Jogo / Categoria:** Compara média de viewers, pico, seguidores/hora, subs e doações por jogo.
* **Pós-Produção:** Gera **Capítulos para YouTube** a partir dos marcadores, consulta a **Galeria de Clips**, exporta relatórios visuais em **HTML/PDF** (com gráfico SVG) ou todo o histórico em **CSV (Excel)** e envia resumos para o Discord.

---

## 12. Sistema, Cópias de Segurança e Atualizações

Em **Definições -> Sistema & Idioma**: alterna entre **PT-PT** e **EN**, ativa o **Arranque automático com o Windows** (minimizado na bandeja), ajusta o limite de CPU para alertas OBS, faz **Backup/Restauro `.zip`** (sem cache WebView2) e verifica atualizações no GitHub.

---

## 13. Tabela Completa de Atalhos de Teclado

| Atalho | Âmbito | Ação |
| :--- | :--- | :--- |
| **`Ctrl + K`** | Na aplicação | Abrir Paleta de Comandos & Pesquisa Rápida |
| **`Ctrl + Shift + M`** | Global | Criar Marcador de Edição (+ Twitch se online) |
| **`Ctrl + Shift + C`** | Global | Criar Clip na Twitch e guardar na galeria |
| **`Ctrl + Shift + P`** | Global | Ativar / Sair da Macro Pânico / BRB |
| **`Ctrl + Shift + R`** | Global | Guardar Replay Buffer no OBS Studio |
| **`Ctrl + Shift + 1/2/3`** | Global | Alternar para a 1.ª, 2.ª ou 3.ª Cena do OBS |
| **`Ctrl + Alt + 1` até `6`** | Global | Disparar Botões 1 a 6 do Soundboard |

---

## 14. Resolução Rápida de Problemas (FAQ)

* **AST Remote não abre no telemóvel:** Confirma o mesmo Wi-Fi, testa primeiro `Testar neste PC`, verifica o IP `192.168.x.x` na lista e permite o `ASTStudio.exe` no Windows Firewall (Redes Privadas).
* **Erro de permissão na Twitch:** Renova a sessão em **Definições -> Ligar Conta Twitch (OAuth)**. Anúncios, Sondagens e Previsões exigem conta Affiliate/Partner; Clips e Shoutouts exigem stream em direto.
* **Pasta de dados locais:** `%LocalAppData%\ASTStudio`.

## Compilar a partir do Código-Fonte

```powershell
git clone [https://github.com/ChainsPT/ASTStudio.git](https://github.com/ChainsPT/ASTStudio.git)
cd ASTStudio
dotnet run
```