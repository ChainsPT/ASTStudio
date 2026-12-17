# AST Studio — All-in-One Broadcast Hub for Streamers

[![Version](https://img.shields.io/badge/Version-v1.0.0-9146FF?style=for-the-badge)](https://github.com/ChainsPT/ASTStudio/releases/latest)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20(x64)-0078D6?style=for-the-badge)](https://github.com/ChainsPT/ASTStudio/releases/latest)
[![Languages](https://img.shields.io/badge/Languages-EN%20%7C%20PT--PT-10B981?style=for-the-badge)](#)
[![License](https://img.shields.io/badge/License-MIT-64748B?style=for-the-badge)](LICENSE)

> **Language / Idioma:** **[EN] English** *(reading now)* | **[PT-PT] [Documentação em Português (README.pt-PT.md)](README.pt-PT.md)**

**AST Studio** is a native Windows broadcast hub engineered to consolidate **every part of a streamer's workflow into one fast desktop app**: real-time **Twitch (Helix + EventSub)** control, **OBS Studio (WebSocket v5)** production & live audio mixing, **StreamElements** live tips, a wireless **Mobile Stream Deck via QR Code (AST Remote)**, zero-latency **Local OBS Overlays**, a custom **Soundboard**, native **Windows Now Playing** detection, a **Going Live Blaster**, **Automated Twitch Chat Timers**, and **Post-Stream Reports with Content Intelligence**.

Everything runs 100% locally on your PC — no subscriptions, no cloud lock-in, and full ownership of your data.

---

## Table of Contents

1. [Requirements & Installation](#1-requirements--installation)
2. [Interface Tour & Fast Navigation](#2-interface-tour--fast-navigation)
3. [Initial Setup (Step by Step)](#3-initial-setup-step-by-step)
4. [Live Control — Your On-Air Cockpit](#4-live-control--your-on-air-cockpit)
5. [AST Remote — Wireless Mobile Stream Deck (QR Code)](#5-ast-remote--wireless-mobile-stream-deck-qr-code)
6. [Local OBS Overlay Engine (Browser Sources)](#6-local-obs-overlay-engine-browser-sources)
7. [Audio & Media — Now Playing + Studio Soundboard](#7-audio--media--now-playing--studio-soundboard)
8. [Planner & Going Live Blaster](#8-planner--going-live-blaster)
9. [Growth & Bot — Goals, Sponsors, Schedule PNG & Chat Timers](#9-growth--bot--goals-sponsors-schedule-png--chat-timers)
10. [Social Hub — Persistent Multi-Browser with RAM Hibernation](#10-social-hub--persistent-multi-browser-with-ram-hibernation)
11. [Post-Stream Reports & Content Intelligence](#11-post-stream-reports--content-intelligence)
12. [System, Backups & Auto-Updates](#12-system-backups--auto-updates)
13. [Complete Keyboard Shortcuts Reference](#13-complete-keyboard-shortcuts-reference)
14. [Troubleshooting (FAQ)](#14-troubleshooting-faq)

---

## 1. Requirements & Installation

* **OS:** Windows 10 (1903+) or Windows 11 (64-bit).
* **OBS Studio:** Version 28+ *(built-in WebSocket v5 server)*.
* **WebView2 & .NET 10:** The .NET runtime is bundled; if WebView2 is missing on Windows 10, the installer downloads it automatically.

**Install:**
1. Download **`ASTStudio-Setup-v1.0.0.exe`** from **[Releases](https://github.com/ChainsPT/ASTStudio/releases/latest)**.
2. Run the setup wizard in **English** or **Português**.
3. On first launch, allow Windows Firewall access on *Private Networks* if you plan to use **AST Remote** over Wi-Fi.

---

## 2. Interface Tour & Fast Navigation

| Section | Tab | Purpose |
| :--- | :--- | :--- |
| **ON AIR** | **Live Control** | KPIs, live audience chart, OBS scenes/mixer/sources, Twitch actions, Presets, EventSub & Markers. |
| **ON AIR** | **Audio & Media** | Native Windows *Now Playing* (Spotify, YouTube Music, Apple Music) and custom Soundboard. |
| **PRODUCTION** | **Planner** | Pre-Live Checklist, Run of Show script, Quick Stream Notes & Content Ideas bank. |
| **PRODUCTION** | **Growth & Bot** | Real-time Goals, Sponsor Briefings with timer, Weekly Schedule PNG & Automated Chat Timers. |
| **PRODUCTION** | **Social Hub** | Embedded persistent multi-browser (Twitch Studio, X, Instagram, TikTok, YouTube Studio, Discord, SE). |
| **ANALYTICS** | **Reports** | Stream history, trend chart, Game analytics, CSV, HTML/PDF, YouTube Chapters & Clip Gallery. |
| **SYSTEM** | **Settings** | Twitch OAuth, OBS, StreamElements, Discord Webhook, Language, Backup & Update Checker. |

**Title bar essentials:** `START/END SESSION`, `GOING LIVE`, `Search (Ctrl+K)`, `PT / EN`, `OVERLAYS`, `REMOTE`, `COMPACT / NORMAL` (vertical 2nd monitor mode), and **System Tray**.

---

## 3. Initial Setup (Step by Step)

1. **Twitch (Helix + EventSub):** Under **Settings -> Twitch**, open *Twitch Dev Console*, register an app with **OAuth Redirect URL** = `http://localhost:3000`, copy its **Client ID** (no *Client Secret* needed), paste it in AST Studio, and click **Connect Twitch Account (OAuth)**.
2. **OBS Studio (WebSocket v5):** In OBS, open **Tools -> WebSocket Server Settings**, enable the server on port `4455`, copy the password (if enabled), and click **Connect / Test OBS** in AST Studio.
3. **StreamElements:** Under **Settings -> StreamElements**, open your dashboard, toggle **Show Secrets**, copy your **JWT Token** *(never show this on stream)*, and click **Connect / Test StreamElements**.
4. **Discord Webhook:** Create a Webhook in your Discord channel settings, paste the URL in **Settings -> Channel & Discord**, and click **Test Webhook**.

---

## 4. Live Control — Your On-Air Cockpit

* **Live KPIs:** Current/Peak/Avg Viewers, Followers, Subs & Gift Subs, Bits, Raids, and Donations (StreamElements + **`+ Donation`** manual entry).
* **OBS Control, Mixer & Sources:** One-click scenes, live FPS/CPU/Dropped Frames, `STREAM`, `REC`, `BUF`, `REPLAY` (`Ctrl+Shift+R`), two-way synchronized Audio Mixer, and active scene source toggling.
* **Panic / BRB Macro (`Ctrl+Shift+P`):** 1st click switches to your BRB scene, mutes mic, enables *Emote-Only* chat, and posts a chat announcement; 2nd click (`EXIT BRB`) restores your previous scene, unmutes mic, and reopens chat.
* **Twitch Quick Actions:** Ads (`30s/60s/90s`), `Slow Mode`, `Followers Only`, `Emote Only`, highlighted `Announce`, `Shoutout`, `Raid`, and a dedicated **Polls & Predictions** window.
* **Presets, EventSub, Markers & Clips:** Save *Title + Game + Tags + OBS Scene* bundles, track live events, drop timestamps (`Ctrl+Shift+M`), and create clips (`Ctrl+Shift+C`) saved automatically in `Clips (N)`.

---

## 5. AST Remote — Wireless Mobile Stream Deck (QR Code)

Click **`REMOTE`**, pick your LAN IP (`192.168.x.x`), and scan the **QR Code** from any phone on the same Wi-Fi (secured with a 6-digit PIN, no app install required). Control OBS scenes, Stream/Rec/Replay, Markers, Clips, Panic/BRB, Ads, Chat Modes, Music, Soundboard, and Presets.

---

## 6. Local OBS Overlay Engine (Browser Sources)

Click **`OVERLAYS`**, select a visual theme (*Studio Dark*, *Glass*, or *Minimal*), and paste any URL into OBS (**Sources -> + -> Browser**):

| Overlay | Route | Recommended Size | Behavior |
| :--- | :--- | :---: | :--- |
| **Goal Bar** | `/overlay/goal?theme=dark&index=0` | `600 x 90` | Syncs with your 1st goal (`index=1` for 2nd). |
| **Latest Events** | `/overlay/events?theme=dark` | `920 x 70` | Latest Follow, Sub/Gift, Donation & Raid/Bits. |
| **Sponsor Card** | `/overlay/sponsor?theme=dark` | `540 x 175` | Visible only while a sponsor timer is running. |
| **Live Alerts** | `/overlay/alerts?theme=dark` | `620 x 180` | Animated alerts (includes Test Alert button). |
| **Now Playing** | `/overlay/nowplaying?theme=dark` | `460 x 95` | Slides in automatically when music plays. |

---

## 7. Audio & Media — Now Playing + Studio Soundboard

* **Now Playing:** Reads **Spotify, YouTube Music, Apple Music, VLC, or browser** playback natively via Windows SMTC, with transport controls, Twitch chat posting, OBS Overlay, and optional `NowPlaying.txt` output.
* **Soundboard:** Load `.mp3`, `.wav`, `.m4a`, or `.aiff` files, select your audio output device, control master/per-pad volume, use `STOP ALL`, and trigger pads 1-6 via `Ctrl+Alt+1` to `Ctrl+Alt+6` or AST Remote.

---

## 8. Planner & Going Live Blaster

* **Planner:** Pre-Live Checklist (mirrored on Live Control), Run of Show with durations/links, auto-saving Quick Notes, and Content Ideas.
* **Going Live Blaster:** Generates *16:9* and *9:16* PNG banners, posts straight to Discord with image attachment, and copies text + graphics for other socials.

---

## 9. Growth & Bot — Goals, Sponsors, Schedule PNG & Chat Timers

Use the top section filters (**All · Goals · Sponsors · Schedule PNG · Chat Timers**) to manage live goals, sponsor countdowns, a **1280x720 Weekly Schedule PNG** generator (copy or post to Discord), and **Automated Twitch Chat Timers** with no external bot.

---

## 10. Social Hub — Persistent Multi-Browser with RAM Hibernation

Keep *Twitch Studio, X, Instagram, TikTok, YouTube Studio, Discord*, and *StreamElements* logged in, use **Split View** side by side, and click **`HIBERNATE`** to suspend idle tabs and save RAM while gaming.

---

## 11. Post-Stream Reports & Content Intelligence

* **Game / Category Analytics:** Ranks your games by average viewers, peak, followers/hour, subs, and donations.
* **Post-Production:** Generates **YouTube Chapters** from markers, manages your **Clip Gallery**, exports visual **HTML/PDF** reports (with SVG viewer graph) or full **CSV (Excel)** history, and posts Discord recaps.

---

## 12. System, Backups & Auto-Updates

Under **Settings -> System & Language**: live-switch **EN / PT-PT**, enable **Start with Windows** (minimized to tray), configure OBS CPU health alerts, create/restore `.zip` backups (excluding WebView2 cache), and check GitHub releases.

---

## 13. Complete Keyboard Shortcuts Reference

| Shortcut | Scope | Action |
| :--- | :--- | :--- |
| **`Ctrl + K`** | In-App | Open Quick Command & Search Palette |
| **`Ctrl + Shift + M`** | Global | Drop Edit Marker (+ Twitch Marker when live) |
| **`Ctrl + Shift + C`** | Global | Create Twitch Clip & log to gallery |
| **`Ctrl + Shift + P`** | Global | Toggle Panic / BRB Macro |
| **`Ctrl + Shift + R`** | Global | Save OBS Replay Buffer |
| **`Ctrl + Shift + 1/2/3`** | Global | Switch to OBS Scene 1, 2, or 3 |
| **`Ctrl + Alt + 1` to `6`** | Global | Trigger Soundboard Pads 1-6 |

---

## 14. Troubleshooting (FAQ)

* **AST Remote won't open on phone:** Ensure same Wi-Fi, click `Test on this PC` first, pick the `192.168.x.x` IP, and allow `ASTStudio.exe` in Windows Firewall (Private Networks).
* **Twitch permission error:** Reconnect in **Settings -> Connect Twitch Account (OAuth)**. Ads, Polls, and Predictions require Affiliate/Partner status; Clips and Shoutouts require an active live stream.
* **Local data folder:** `%LocalAppData%\ASTStudio`.

## Build from Source

```powershell
git clone [https://github.com/ChainsPT/ASTStudio.git](https://github.com/ChainsPT/ASTStudio.git)
cd ASTStudio
dotnet run
```