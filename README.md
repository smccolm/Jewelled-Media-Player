# 💎 Jewelled Media Player

![Windows 11 x64](https://img.shields.io/badge/Windows_11-x64-0078D4)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](./global.json)
![WPF](https://img.shields.io/badge/UI-WPF-5C2D91)
[![Version](https://img.shields.io/badge/Version-v0.1.20-00875A)](./Directory.Build.props)

A local music and video player for **Windows 11** with a Winamp-inspired layout and a custom **Emerald** skin.

Keep a playlist open on the left, play a different queue on the right, or fold both panels away and leave just the player on your desktop.

![Emerald with the Suno playlist on the left and Naraphim – Echoes Fade VI selected in the queue at 0:37 of 4:22](./Assets/screenshot.png)

---

## 🎵 How It Works

1. Drop music onto the queue, or press **Ctrl+O** to open files.
2. Click a track in the queue to play it. An emerald highlight and a small set of bars mark the current track.
3. Press **Ctrl+N** to create a playlist. Drag songs from File Explorer or the queue onto its name or track list to add them at the end.
4. Click a playlist to browse and edit it while the queue keeps playing. Double-click the playlist to load it and start playback.

Each panel has its own save button. The diskette on the player saves the queue back to the playlist it came from. The one in the Playlists header saves the playlist you’re editing.

---

## ✨ The Emerald Skin

- **Compact player** — Hide the queue and Playlists independently. The angled corners and notches reveal the desktop underneath.
- **Resizable panels** — Drag the centre divider to change the width of Playlists. Hide the queue and Playlists moves below the player to match its width. Its previous width returns when it moves back to the left.
- **Multiple monitors** — Open and close panels on the current display. Emerald remembers the window position and panel widths between sessions.
- **Video window** — A silver-set emerald crowns the frame. Click the round stone to play or pause. The four-corner button or F11 hides the entire frame for fullscreen viewing.
- **Jewel effects** — Play has two rings of triangular facets. Stop has a square center. Both use [ray-traced emerald cuts](./Tools/GemCuts) for the stone and its moving reflection. A four-point star catches a different spot on the rim each time. While idle, Play or Pause sparkles every 7–16 seconds and Stop every 20–40 seconds. The two stars never overlap.

Press **Ctrl+Alt+B** to turn the bling on or off. Emerald remembers your choice and respects the Windows animation and high contrast settings.

---

## 🎧 Playback & Playlists

| Feature | Details |
|---|---|
| Audio | MP3, FLAC, WAV, Ogg Vorbis, Opus, AAC, M4A and ALAC |
| Video | MP4, MKV and WebM in a separate video window with fullscreen and subtitle controls |
| Playlist files | Import local M3U, M3U8 and PLS playlists. Export to M3U8. |
| Queue editing | Drag to reorder, select multiple tracks, undo and redo changes |
| Playback controls | Shuffle, repeat, seek, Windows media keys and optional position recall |
| Library | Local SQLite database with saved playlists, drafts, queue and preferences |

Playback works offline. You don’t need an account or a separate VLC installation.

---

## 🚀 Build & Run on Windows 11

This repository contains the source for **v0.1.20**, an unsigned development build.

### 1. Prerequisites

- Windows 11 x64
- PowerShell 7
- .NET 10 SDK matching [global.json](./global.json)
- Git, or a downloaded copy of this repository

### 2. Build the portable player

Run these commands in PowerShell from the repository folder.

```powershell
.\Build.ps1
.\Publish.ps1
.\artifacts\Release\Emerald.exe
```

The first build downloads dependencies from NuGet. To move the player to another PC, copy the entire `artifacts\Release` folder. It includes the .NET runtime and LibVLC.

### 3. Optional installer

After publishing, run the packaging script to create a per-user Windows installer.

```powershell
.\Package.ps1 -NoPublish
```

The installer is written to `artifacts\Jewelled-Setup-0.1.20-x64.exe`.

---

## ⌨️ Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Space` | Play or pause |
| `Ctrl+O` / `Ctrl+Shift+O` | Open files or a folder |
| `Ctrl+←` / `Ctrl+→` | Previous or next track |
| `←` / `→` | Seek five seconds outside lists, sliders and text fields |
| `Ctrl+E` / `Ctrl+Q` | Show or hide Playlists or the queue |
| `Ctrl+N` / `F2` | Create or rename a playlist |
| `Ctrl+S` / `Ctrl+Shift+S` | Save the queue or save it as a new playlist |
| `Ctrl+F` | Search the active list |
| `Ctrl+Z` / `Ctrl+Y` | Undo or redo a list edit |
| `Ctrl+Alt+B` | Toggle jewel effects |
| `F10` / `F11` | Open the player menu or toggle fullscreen video |

---

## 💾 Library & Backups

Emerald stores your profile in `%LOCALAPPDATA%\Emerald`. Select **F10 → Settings → Back up library** to create `backup.db` in that folder. Back up your music and video files separately.

See the [player guide](./docs/Guide.md) for recovery steps, detailed controls and troubleshooting.

---

## 📂 Project Structure

| Folder | Contents |
|---|---|
| [Player](./Player) | WPF interface, jewel rendering, playback worker and SQLite storage |
| [Core](./Core) | Playlist, queue, layout and playback rules |
| [Cli](./Cli) | Command-line client |
| [Mcp](./Mcp) | Model Context Protocol server for local clients |
| [Tests](./Tests) | Unit tests, generated media fixtures and desktop automation |
| [docs](./docs) | [Architecture](./docs/Architecture.md), [test results and limitations](./docs/Report.md) and [third-party notices](./docs/NOTICE.md) |

After building, run `.\Test.ps1 -Suite Fast` for the unit tests. The [testing guide](./docs/Guide.md#build-and-verification) covers playback, desktop and multi-monitor checks.

---

## 🤖 Optional Local Automation

The CLI and MCP bridge can inspect the queue, control playback and edit playlists. Access starts disabled. Use **F10 → Automation access** to grant a level of access for 30 minutes, or revoke it early from the player.

Read the [automation guide](./docs/Automation.md) before connecting a client. Other programs running in the same Windows session can use an active grant.
