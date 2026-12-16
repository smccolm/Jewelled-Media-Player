# Implementation and boundaries

## Processes

```text
WPF real controls / Windows media keys ────┐
CLI ──────┐                               │
MCP stdio ┴─ current-user named pipe ──> dispatcher ───> Session rules
                                          │                  │
                       anonymous pipes    │                  └─> ordered Store writer ─> SQLite WAL
   LibVLC / native video in WPF <─────────┘
         └─ state, time, tracks, generation ──> dispatcher ──> WPF / Windows media status
```

The main executable owns a profile file lock. Another launch reports a busy profile. It does not activate the existing window. The decoder runs as a child process with its own STA message pump, one LibVLC instance and a native child window. Exit closes stdin and the worker receives an EOF. If needed the host bounds its wait and terminates that child. Worker crashes leave player state in the parent. Playback retries on the next explicit Play. Generation checks discard obsolete reports.

## Transport

The decoder creates the [WPF video window](../Player/VideoWindow.xaml) on the first video output. The Windows Forms message pump dispatches commands through the same native panel for audio and video. The panel keeps its handle when attached to WindowsFormsHost, resized, hidden and reopened. The frame uses [WindowChrome](https://learn.microsoft.com/en-us/dotnet/api/system.windows.shell.windowchrome?view=windowsdesktop-10.0) for caption and resize behavior. The controls and stones sit outside the [native video region](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/technology-regions-overview). Fullscreen gives that entire window to the video surface.

At the end of a track, the decoder releases the media and keeps the window in place. The queue sends either an open command for the next track or a stop command to dismiss the window. The decoder reports video output separately from window visibility. It waits for the new input to report audio with zero [video tracks](https://videolan.videolan.me/vlc-3.0/group__libvlc__video.html) before dismissing a retained window during playback.

```text
stopped or restored paused -> open generation -> opening / buffering -> observed playing
observed playing <-> observed paused -> seek at the current pause state
end -> repeat current / choose next / finish
error -> failed -> manual retry or next
stop -> invalidate generation -> reset elapsed, keep current occurrence
```

The decoder samples the engine every 125 ms. Position is based on native observations. A pointer gesture previews locally, then commits on release. The progress checkpoint timer is separate. The short Vorbis fixture exposed an immediate end on resume after seek. The worker now adapts eligible mono/stereo Vorbis streams to seekable float WAVE in bounded blocks through NVorbis, without a temporary decoded file. Other streams go through LibVLC directly. Test mode can replace the audio endpoint with a 48 kHz mono PCM callback and measure the dominant tone. Tests also compare hashes of native frame captures.

## Editing

```text
saved playlist revision ──> editor working rows + base
                     └────> queue snapshot + source ID + base + current occurrence
queue save -> source unchanged? -> commit new revision -> refresh clean editor
                    └─ stale -> compare or save separately
editor save -> commit draft -> live queue remains at its previous base
```

Each addition has a distinct occurrence ID. Media IDs use a hash of the normalized local path. Moves retain occurrences. Relinking changes the media identity. The editor and queue maintain separate in-memory undo and redo stacks. Save, replacement and restart bound undo history. Deleted playlists are retained until restored. A recent snapshot history is retained in SQLite. Schema 1 uses serialized session snapshots in state, the five preceding snapshots, and a separate playback row. The writer serializes captured state off the UI thread and commits in order. It does not yet use normalized library tables, an indexed library or paged storage. A failed write can leave newer in-memory changes pending. Coarse session-wide revisions can reject unrelated changes.

## Local access

```text
owner grants a 30-minute tier -> validate pipe account, session and sibling client path
 -> check scope, revision and retry key -> UI dispatcher -> response
owner revokes / deadline / exit -> clear staged IDs and reject further operations
```

Both endpoints check the other process path and Windows session. Requests are length-limited, time-limited and processed through the UI thread. The server accepts four concurrent clients. Staged recordings are chosen by the owner. Clients see IDs and bounded metadata. They cannot submit file paths or export destinations. Diagnostic and playback event coverage is partial. The recent activity list is in memory. The test-profile mode is a separate trusted harness with its own endpoint and generated files.

This is a same-user desktop trust model. Programs able to invoke the installed CLI or MCP executable in the same session share the active grant. The pairing protocol lacks per-client cryptographic capabilities, explicit remote-pipe rejection and a separate policy authority. Do not grant access on a shared or untrusted desktop. There is no external listener, automatic model request or telemetry. An external MCP client may send results to its own provider.

The native worker isolates crashes and runs with the interactive account's file rights. It is not an AppContainer. LibVLC receives read-only streams, runs from the bundled x64 directory, and omits discovery, Lua and most network access plugins. TagLib metadata is read in the parent. Physical file identity, all reparse points, nested container references and every native plugin have not been independently restricted or traffic-tested. Use local media from trusted sources. Native plugin redistribution and licensing need review before public distribution.

## Extending the app

Use Core/Protocol.cs to register an action and its input fields, define the rule in Core/Library.cs, and route the action in Player/Commands.cs or a restricted broker handler. Add an explicit UI Automation ID, gesture or menu entry, a denial test and a black-box client test. Re-export the catalogue from the released CLI. Use Player/Skin.xaml for reusable controls and Player/EmeraldArt.cs for geometry, material colors and light direction. Preserve semantic names and keyboard access. The assembly name and profile key are independent of the display name in Program.cs, Emerald.csproj and Installer.iss.

Implementation references include [VideoLAN versioning](https://docs.videolan.me/libvlcsharp/docs/versioning.html), [Microsoft.Data.Sqlite asynchronous limitations](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/async), [WPF control virtualization](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/optimizing-performance-controls) and the [official MCP SDK](https://github.com/modelcontextprotocol/csharp-sdk).
