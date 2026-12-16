# Jewelled Media Player evaluation report

## Fullscreen between videos in 0.1.20

Tested December 16, 2026. On 0.1.19 the [playback test](../Tests/VideoPlayback.ps1) caught the window leaving fullscreen when the MP4 ended, before the MKV opened. With separate media and window lifetimes, the same window stayed visible at 1920 × 1080 at both checkpoints. Exiting fullscreen restored the original bounds. Stop cleared fullscreen, and switching from WebM to FLAC hid the video window.

An isolated two-item queue fed the decoder’s observations to the main window. It automatically opened the MKV after the MP4, kept the original window fullscreen and issued Stop after the MKV ended. The window closed. Esc restored the previous size in the [window checks](../Tests/VideoWindow.ps1). All 44 unit tests, four layouts and 67 requests per client passed. Both the portable copy and extracted installer matched all 740 files in the inventory.

## Emerald video window in 0.1.19

Tested December 16, 2026. The [window checks](../Tests/VideoWindow.ps1) rendered the frame at 352 × 195, 824 × 518 and 1184 × 720. They verified resize and title-bar hit tests, the caption buttons, the Bling switch and the native video handle across layout changes. Fullscreen filled the 1920 × 1080 display. Maximizing originally put seven pixels of trim beyond each edge. Accounting for the Windows resize border brought all four edges inside the work area. The window restored its previous size after fullscreen from both normal and maximized states.

The [playback test](../Tests/VideoPlayback.ps1) paused and resumed a generated MP4 with the round emerald, closed the video, then opened it again in the same worker. A window entirely outside the desktop gave a black frame around the decoded image in the first Windows capture. Positioning the paused fixture behind the other windows without activating it captured the frame and the native picture together. MP4, MKV and WebM each produced two distinct frame hashes and a 480 Hz tone.

All 44 unit tests, the playlist drop checks and the four main layouts passed. The CLI and MCP clients each passed 67 requests. The portable build and the extracted installer each matched all 740 files in the inventory.

## Playlist drops in 0.1.18

Tested December 16, 2026. In 0.1.17, dropping a FLAC over the first row of a two-song playlist in an offscreen window put it in the empty queue. The same test in 0.1.18 put the FLAC third in the playlist and left the queue empty. The player now reads the position from the [WPF drag event](https://github.com/dotnet/wpf/blob/main/src/Microsoft.DotNet.Wpf/src/PresentationCore/System/Windows/DragDrop.cs) and reports the [copy effect](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/drag-and-drop-overview#drag-and-drop-effects) for additions.

The [drop test](../Tests/PlaylistDrop.ps1) sent file and row data through WPF’s drop target. It covered the first row, blank space, column header, playlist names, an empty playlist, switching playlists during a scan, undo and reordering. It simulated Windows drag events without moving a physical mouse. Both automation clients passed 67 requests, including appending during playback and restoring the draft after restart.

All 44 unit tests and the four layout checks passed. The extracted installer matched the 740-file inventory.

## Sparkle placement in 0.1.17

Play and Stop each choose a new position around the gem for every idle sparkle. Each button remembers its own two most recent positions and keeps the next star at least 45° away from both. The WPF checks covered 32 placements per button and the handoff when hovering either button. The README shows the supplied Echoes Fade VI screenshot at its original 1034 × 816 resolution.

An offscreen run simulated exposed controls and recorded five Play flashes and two Stop flashes. Each star stayed in place through its fade. None of the 3,381 samples showed both stars at once.

All 43 tests passed. The taskbar copy and the published player rendered identical images for all four layouts. The portable folder and extracted installer matched the 740-file inventory. The CLI and MCP checks each passed 64 requests.

## Stop sparkle timing in 0.1.16

Stop now sparkles every 20–40 seconds while idle. Play or Pause keeps its 7–16 second interval. The scheduler left at least 1.5 seconds between starts across 100,000 simulated events. The player also passed checks for hovering either button while the other sparkles, including input arriving before the next frame.

An offscreen run of the taskbar build simulated exposed controls and sampled the actual animation clocks. Stop first sparkled at 23.28 seconds and again 33.21 seconds later. Play sparkled five times. None of the 3,623 samples showed both stars at once.

All 43 tests passed. The four layouts matched between the taskbar and versioned builds. Both the portable folder and extracted installer matched the 740-file inventory. The CLI and MCP checks each passed 64 requests.

## Starburst Play and Pause in 0.1.15

The Starburst #58 cut retains 80 triangular upper faces and adds a second tier underneath, bringing the pavilion to 64 faces. A capture from the executable targeted by the taskbar shortcut showed 6,290 changed pixels compared with 0.1.14, all inside Play. The embedded stone and moving light map matched the selected preview byte for byte. Both Stop assets stayed unchanged.

All 42 tests passed. The four layouts and lighting checks passed. Both the portable player and installer extraction matched the 740-file inventory. The CLI and MCP checks each passed 64 requests.

## Ray-traced gems in 0.1.14

Play has 80 triangular crown faces. Stop retains the selected square-centered cut. The [geometry and optics tool](../Tools/GemCuts) reproduced all four embedded images byte for byte on the build machine. A compact player comparison found 9,839 changed pixels, all inside the two stones.

The measurements below use the same exposed ring from 58.55% to 96.8% of each stone’s radius, excluding the symbols and metal. RGB values are mean sRGB channel codes on a 0–255 scale. Y is the mean linear relative luminance.

| Normal-size render | R | G | B | Y |
| --- | ---: | ---: | ---: | ---: |
| Reference D | 6.36 | 110.32 | 51.52 | 0.13779 |
| Play | 7.36 | 111.19 | 52.60 | 0.13564 |
| Stop | 6.37 | 111.20 | 51.69 | 0.13329 |

All 42 tests passed. The visual checks covered the four panel layouts, reflections, idle timing and reduced motion. The extracted installer and the portable player each matched the 740-file inventory. The CLI and MCP checks each passed 64 requests.

## Stop button in 0.1.13

Stop uses Play’s emerald palette on 80 triangular faces. The static stone and hover reflection share the same geometry. The compact player comparison against 0.1.12 found 3,503 changed pixels, all inside Stop.

At 64 pixels, the average color of the stone was within two levels of the Play cut on each RGB channel. The sample covered a ring from 15 to 24.8 pixels from the button center to exclude the silver square and rim. The mean absolute difference in green between pixels two positions apart rose from 25.7 for the Play cut to 32.8 for the new cut. This measures local contrast in the render.

## Stop button in 0.1.12

Stop has a polished silver rim and small triangular emerald facets around its silver square. The hover reflection uses the same triangles as the stone. In the compact player, all 5,270 pixels that changed from 0.1.11 were inside Stop.

All 37 unit tests passed. The four layouts retained their transparent edges, and the lighting checks covered idle sparkles, reduced motion and disabling effects. The portable player and the extracted installer each matched the 740-file inventory.

## Stop facets and idle sparkles in 0.1.11

Stop has a stepped octagonal cut around the square glyph. Its hover reflection follows those faces. Play and Pause share a single lower-right sparkle every 7–16 seconds. One timer schedules button sparkles and the existing highlights on the frame and sliders.

An unobscured portable player showed two Play sparkles 15.245 seconds apart and a smaller glint between them. The window stayed still for 17 seconds with effects disabled. Offscreen checks exercised all 12 other enabled buttons in the sample layout, including controls without gemstone surrounds, plus cancellation on reduced motion and minimization.

## Playback clock in 0.1.10

A local MP3 with a duration of 460,224 ms reproduced an elapsed time of 462,953 ms after seeking near the end. Repeating the same seek with this build held the clock at 7:40 while the remaining audio finished. The decoder still signals the end of the track. The clock cannot trigger a skip.

All 37 unit tests passed. The offscreen player checked the elapsed counter, seek bar, backward seeking, a missing duration update and the transition to the next track. A temporary profile with an out-of-range saved position restored and saved the corrected value. Both automation clients completed their 64-request tests. Installer extraction and the portable player matched the 740-file inventory.

## Taskbar icon in 0.1.9

The Windows icon uses the silver play triangle from the deck. The embedded 16, 24, 32, 48, 64, 128 and 256 pixel images matched the source icon pixel for pixel. Windows returned the play glyph for both the pinned shortcut and the running test window at 16 and 32 pixels.

All 30 unit tests and the offscreen visual checks passed. Installer extraction verified 740 files. Portable publishing now accepts the Git revision suffix in the executable version. The playback engine is unchanged.

## 0.1.8 evaluation

Tested December 13, 2026 on Windows x64 build 26300. No clean-machine, baseline laptop or dedicated audio endpoint was available. The build is unsigned. Keep it for private evaluation.

### Local build results for 0.1.8

The [build and verification steps](Guide.md#build-and-verification) produce local outputs in `artifacts/`. The figures and hashes below refer to the evaluated build. Generated media, binaries, images and raw logs stay outside Git.

- Self-contained Windows player and per-user installer. The portable Release folder matches all 740 files in Release-0.1.8 and occupies 277,302,501 bytes. Keep the directory intact.
- SHA-256 manifest, file inventory, dependency list and [notices](NOTICE.md). The installer SHA-256 is `6802474404EA0259424C8CDFAA811EDBDFF5EC61174626B463EBB1267639B0BF`.
- C# 14, .NET SDK 10.0.405 and runtime 10.0.16, WPF, CommunityToolkit.Mvvm 8.4.2, Microsoft.Data.Sqlite 10.0.16, TagLibSharp 2.3.0, LibVLCSharp 3.10.2, VideoLAN.LibVLC.Windows 3.0.24, NVorbis 0.10.5, ModelContextProtocol.Core 2.4.1, Inno Setup 6.7.3. NuGet audit returned no listed vulnerable packages for the configured sources. The native codec security and distribution review is incomplete.

## Transparent window edges in 0.1.8

The window follows the angled edges of the jewel frames. The exposed corners and notches let the desktop show through. The center divider and the interior junction between all three panels stay solid. The visible bevels provide horizontal, vertical and diagonal resize grips.

The [screenshot](../Assets/screenshot.png) shows the seven cutouts in the full layout. The visual tests counted clear spans around the perimeter of the full player, player with Playlists, player with queue and compact player. The counts were 7, 6, 6 and 4 respectively. The live window tests verified that Windows passes clicks through the cutouts, recognizes all eight resize directions and leaves the center divider interactive. They repeated the full layout after resizing Playlists.

## Stacked playlist durations in 0.1.7

With Playlists on the left at 556 DIPs, moving it below a 467-DIP player could leave the rows wider than the header. A test with 71 sample tracks and long titles reproduced the missing times. The row divider was 62 DIPs too far right.

Rows now follow the visible list width, excluding the scrollbar. The stacked view keeps track times visible and shortens long titles with an ellipsis. The layout checks measured zero offset at both edges of the Length column, including after scrolling and after reopening Playlists with Length widened from 95 to 125 DIPs.

## Independent panel widths in 0.1.6

The player and queue share one preferred width. Playlists has a second preferred width when it sits on the left. The center divider and left edge resize Playlists. The right edge resizes the player. When stacked, Playlists shares the player's width, leaving the independent left-hand setting available for the next side-by-side layout. New profiles default to 472 DIPs for the player and 455 for Playlists. Older profiles derive the initial values from the saved window sizes and split.

The 17 width checks ran from the portable executable. They used native window resizing and Windows UI Automation for the divider and buttons. With the player at 660 DIPs, moving the divider reduced the left panel from 531 to 486 DIPs. Resizing the stack to 596 DIPs then returning to side-by-side view kept Playlists at 486 DIPs and the player at 596. The checks also covered two restarts and a maximize/restore cycle. Unit tests covered old profiles and temporary width limits. The clients set and restored independent widths in their existing restart workflows.

## Monitor placement in 0.1.5

Version 0.1.4 constrained all panel changes to the primary work area. On the second screen the editor toggle moved the player back to the primary display, placing its left edge at 1440 instead of 2870 pixels. Version 0.1.5 reads the window rectangle before resizing and fits the new layout to that monitor's work area in one move. The top-right corner stays fixed wherever space allows. Normal windows save their monitor and offsets relative to its work area. If that display is unavailable, placement falls back to the nearest connected screen.

The 27 desktop checks ran from the usual portable executable with a separate profile. They verified panel visibility and position in both toggle orders, expansion near a bottom-left corner and restart on each of three 1920 × 1080 displays at 96 DPI. Unit tests covered negative origins, displaced work areas, oversize windows, saved positions and scaling up to 200%. Moving a live window between monitors with different scaling and unplugging a display during playback remain untested.

## Volume, scrolling and idle lighting in 0.1.4

The volume knob and scrollbar thumbs now reflect light on hover, press and movement. A separate timer chooses one exposed detail at a time. After an initial 7–11 seconds, it picks a new interval of 7–16 seconds. The player skips covered glint locations and suspends scheduling when hidden or minimized. The same Ctrl+Alt+B switch controls every new effect. No new controls or list row timers are required.

The preview uses the released WPF components with sample data and shortened pauses. The unattended window check ran from the usual portable launch path. It observed two isolated glints about eleven seconds apart. They lasted 906 ms and 760 ms. With effects disabled the window showed no detectable change in the next 17.12 seconds of sampling. The fixture verified movement on volume and queue scroll, an attached playlist scrollbar, an offscreen window, compact mode, minimization and cancellation during an active reflection.

## Jewel effects in 0.1.3

Ctrl+Alt+B controls the new lighting, animated key travel and play/pause crossfade in the main player. The preference defaults to on and persists in the library. The shortcut works while entering a playlist name. No new control appears on the deck. The existing panel fade remains governed by Reduce motion. High contrast and disabled Windows animations also suppress jewel effects.

The animated preview samples the packaged WPF controls at fixed times in a repeating demonstration. The button light responds to interaction and playback changes. The four rendered phases show the two sparkle positions. An offscreen test checked the live reflection and glyph clocks, immediate cancellation, the motion override and return to idle. A keyboard test sent the chord to the foreground test player twice and observed one preference change per press. Both clients verified the saved preference after restart.

## Queue and focus changes in 0.1.2

One plain click starts the chosen queue occurrence. Activation waits for release over the same row so drag initiation does not request playback. A repeated click leaves active playback alone and resumes a paused recording. The independent playlist editor retains double-click activation. Only the current queue occurrence receives the emerald band. Keyboard focus uses a short mint accent.

The queue click test ran in a dedicated profile with muted generated FLAC fixtures. Window-targeted mouse clicks selected and played three successive occurrences, including a duplicate. Windows UI Automation operated Pause and Next, then selected two rows. Moving those rows through the client API preserved playback. The test then returned to single selection with another click. See the clicked row, focused Play button and editing selections. A mouse drag moved a different track to the first row while the original track stayed in the playing state with the same playback generation.

## Playlist column fix in 0.1.1

The header now follows the actual scrollable row area. The Title and Length divider accepts drag, keyboard, double-click reset and automation. The player retains the preferred width across layout changes and restart. Eleven layout checks measured zero horizontal offset between the header and row borders. See the scrolling playlist, resized column and filtered playlist.

The 0.1.8 build used the existing locked dependencies offline. The fast tests, visual checks, desktop automation, both client workflows and isolated installer extraction ran again for this change. The idle and shortcut recordings are from 0.1.4. The queue click and drag evidence is from 0.1.2. The complete codec, denial, launch benchmark, dependency audit and short repeat results below are from the preceding 0.1.0 evaluation. The playback engine was unchanged.

## What ran

| Evidence | Result |
|---|---|
| Locked restore and Release build | Five projects built, zero warnings or errors |
| xUnit | 30 passed, zero failed or skipped. Includes three deterministic 600-step edit sequences. |
| Playback matrix | 12 fixtures opened, advanced, paused, sought, resumed, stopped and exited. A separate in-memory output path returned 48,000 mono samples per file. |
| Desktop | 43 peers in the empty window. UI Automation invoked actual buttons, set volume, edited inline text and operated all four layouts. |
| MCP and CLI | 64 requests on each transport including expected errors. Compared 78 advertised actions, used 19 distinct actions successfully. Reopened a paused queue and independent draft. |
| Default denial | Seven unauthorized reads and edits denied at revision zero. Three targeted tests from the xUnit suite passed again. |
| Installer extraction | 740 packaged file hashes verified. Extracted CLI listed 78 operations and the extracted worker decoded a 400 Hz FLAC tone. No shortcuts or uninstall registration were created. |
| Short repeat check | A 36-second muted run progressed through four generations, with three automatic advances. |

### Playback details

All nine audio samples yielded the expected 400 Hz tone. The fixtures cover 16-bit and 24-bit PCM WAV, FLAC, MP3, Ogg Vorbis, Ogg Opus, AAC in both M4A and ADTS, and ALAC in M4A. MP4 and MKV with H.264 and AAC, plus WebM with VP9 and Opus, each produced the expected 480 Hz tone and two different native frame hashes.

The tests used generated tones. The normal output run used zero application volume. The signal pass measured decoded PCM before physical output. Speaker audibility, WASAPI loopback, marked-signal seek latency, precise A/V sync, gapless playback, subtitle timing, accelerated versus software paths and additional formats remain unqualified. For the 3-second paused seek the Opus fixture reported 3.91 seconds. The other fixtures reported 3 seconds. The test establishes repositioning and resumed playback, with limited precision for Opus.

### Visual check

The comparison renders the actual WPF tree off-screen with seeded display data at 940 × 839 DIPs and a reference-size output. The reference remains external to the app. A live scrollbar uses proportional sizing and additional queue entries fill available space. The menu glyph gives a direct route to settings. Light streaks, glyph edges and type differ from the concept. The compact layout rendered at 480 × 205 DIPs. Live DPI changes, large text, Narrator, motion capture and a full interaction-state baseline need further review.

### Timing

Thirty launches had a p95 of 722 ms to the first CLI response. The minimized test-profile shell used 82.11–89.01 MiB of private committed memory at that point. This includes CLI startup and measures readiness via a local query. It does not establish the 1-second warm deck or 2.5-second cold visible-launch targets, or the 250 MiB combined private working set budget. The machine also ran fixture tests during this measurement.

Across the workflow including two launches, state reads had a 16.92 ms MCP median and 425.11 ms p95. The separate CLI process had a 90.15 ms median and 622.82 ms p95. The two first reads include player startup. The other MCP reads were at most 20.58 ms. The 75 ms connected-command target still needs a sustained benchmark. Interaction p95 below 50 ms, animation at 60 fps, 350 ms first signal, 300 ms seek, idle and playback CPU, 100,000 media entries, a 10,000-item queue and eight hours with 1,000 transitions remain unverified.

## Build notes

1. A standalone worker proved FLAC and MP4 playback. A short Vorbis file ended immediately on resuming a paused seek. The streaming PCM adapter fixed the reproducible failure. An M4A measurement clock stayed at 250 ms while its callback delivered audio. The measurement harness now waits for samples. The independent transport check still requires the clock to advance.
2. The first render clipped Night Drive and compressed the deck capture. Corrected the name rail, render bounds and height restoration, then captured every layout. UI Automation initially queried a zero handle and now waits for the actual window.
3. Night Drive and Daylight exercised independent edits, repeated recordings, source-bound saves and paused restart via both clients. Snapshot-based storage remains a scale limitation.
4. The decoder and video tests above use the shipped x64 native plugin subset. A default output change requests a pause. Physical device removal and playback recovery are unverified.
5. The tests compare the declared bridge catalogues and exercise a subset. The current scope model trusts the interactive user. [Engineering limitations](Architecture.md) apply.
6. The installer compiled and was extracted into the workspace with registration disabled. A full upgrade, registered uninstall, reinstall and offline clean Windows installation are outstanding.

## Acceptance checklist

| Check | Coverage and remaining work |
|---|---|
| AC01 | Bundled worker and extracted FLAC passed. Still need an offline clean host and audible endpoint. |
| AC02 | Core and minimized workflows passed for duplicate identity, draft order, queue save and restore. Human drag-and-diskette walkthrough outstanding. |
| AC03 | Four layouts exercised. Need uninterrupted loopback, scroll-anchor and focus checks while rapidly reversing layout. |
| AC04 | Domain conflict and cancel checks passed. Complete recovery UI and agent decision parity are outstanding. |
| AC05 | Deterministic clients used staged files. Arbitrary approved root browsing, full device workflow, all dialogs and an independent agent trial are outstanding. |
| AC06 | Stale revisions and replay checked through both clients. Real human/agent race and crash-safe external side effects need testing. |
| AC07 | Default denial checked. Full pairing, mid-job revocation, path substitution and outbound traffic audit are outstanding. |
| AC08 | Video surface and changing frame checks passed. Track changes, worker kill and recovery under load remain unverified. |
| AC09 | Background scan and cancellation implemented. Large-directory forced-exit and database fault tests remain outstanding. |
| AC10 | Generated inventory compares registered actions, observed requests and exact IDs in the empty UI. Full independent action enumeration and a release-blocking negative parity test remain outstanding. |

Other limitations include fixed shortcut bindings, incomplete selection and scroll restoration across all layouts, no batch relink or optional indexed library, no automatic activation of an existing instance, limited motion and high-contrast treatment, no verified worker sandbox, and no full-dialog automation. The acceptance checks above remain open.
