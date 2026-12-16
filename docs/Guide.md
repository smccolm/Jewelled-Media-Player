# Jewelled Media Player guide

A local Windows 11 x64 player with an Emerald skin. This is an unsigned development build. The [verification report](Report.md) describes the tests and remaining limitations.

## Play something

[Build and publish the player](../README.md) first. Open `artifacts\Release\Emerald.exe` or run the per-user installer created by `Package.ps1`. Keep the files next to the portable executable. Both versions include .NET and LibVLC. No administrator privileges, separate VLC, account, AI service or network connection are needed for playback.

Press **F10** and choose **About and diagnostics** to verify the version. The volume, scrollbar and idle lighting arrived in 0.1.4. If Bling is already on, hover over the volume control to see a reflection. Pressing Ctrl+Alt+B while Bling is on turns the effects off.

1. Choose **Open files**, **Open folder**, or drop local media on the queue. The menu at the end of the title strip is also available with F10. Video opens in a separate window.
2. Click **+** below Playlists, enter a name, then press Enter. Right-click the name to add files or a folder. Click a playlist once to browse it. Double-click to load and play. A double-click on an editor row starts at that occurrence.
3. **Single-click a queue row to play it.** Clicking the playing track again leaves its position alone. Clicking it while paused resumes it. The playing row has the emerald band and bars. Ctrl-click and Shift-click select rows for editing without starting playback. Small diamonds mark secondary selections. Drag a row before another to reorder, or right-click for more options. The Title and Length headers change the editor view. Use **Commit A–Z order** to edit the underlying order.
4. The deck diskette saves the current queue to its source, even when another playlist is open on the left. A new queue gets a Save As prompt. A separate diskette in the Playlists header saves the editor draft. A bullet marks changed content. On a stale source, compare or save a separate copy.
5. The chevron folds the editor. Use the left arrow on the deck to reopen it. The three dots toggle the queue. Double-click a splitter to reset its width.

## Add songs to a playlist

Drag songs from File Explorer or the queue onto the open playlist’s track list. You can drop on a song, the column header or the space below the last song. Emerald appends the songs to the end of the draft and keeps the queue playing. If you sorted the view, click the same column header again to see the playlist order.

You can also drop songs directly on a playlist name, even while another playlist is open. Dragging a track from the open playlist onto another name copies it there. Dragging within the same track list still reorders songs.

Select the destination playlist to review the changes. Use **Save Edits** in the Playlists header to save them, or focus the playlist and press **Ctrl+Z** to undo the drop.

## Watch a video

The separate video window has an emerald and silver frame. Click the round gem in the top left to play or pause. Drag the title bar to move the window and the edges to resize it. Double-click the title bar to maximize or restore.

Use the four-corner button or **F11** for an edge-to-edge picture. When the next video starts, it stays fullscreen on the same display. Press **Esc** or **F11** to return to the previous window size.

The video window closes when you stop playback, reach the end of the queue or switch to an audio-only track. Closing the video yourself stops playback and leaves the music player open. The video window follows the player’s Bling and Reduce motion settings.

## Resize panels

The angled corners and exposed notches between panels are transparent. Drag the visible silver or emerald rim to resize, including the diagonal corners. The space outside that rim lets clicks reach the window underneath.

Drag the **right edge** to resize the player and its queue. With Playlists on the left, drag the **left edge** or the **center divider** to resize only Playlists. The normal window grows or shrinks to fit. The divider also accepts the left and right arrow keys. Double-click it to reset the left panel width.

Both widths survive hiding panels and restarting the player. When Playlists is below the player it always matches the player's width. Resizing that stack leaves the saved left-hand width intact. If the screen is too narrow, the left panel can temporarily shrink or stack below the queue. Maximized windows fill the available space until you restore them.

Opening and closing either panel keeps the player on its current monitor. The deck's top-right corner stays in place whenever the new layout fits. Expanding near an edge moves the window just enough to stay within that screen's work area. Closing the player in a normal window saves the monitor and position for next time.

Drag the divider between **Title** and **Length** in the playlist header. Drag left to widen Length or right to show more of each title. With the divider focused, use the left and right arrow keys. Double-click to reset. The player remembers your width when you close it. Long titles shorten with an ellipsis so the track times stay visible when you switch between side-by-side and stacked panels.

The player starts with an empty library. The tracks in the [screenshot](../Assets/screenshot.png) belong to the user’s library.

## Shortcuts

**Ctrl+Alt+B** switches the jewel effects on or off while the player has focus. The existing status area confirms the change, and the player remembers your choice. Effects start on by default. The volume knob and scrollbar thumbs reflect light on hover and movement. Buttons catch the light on hover and focus, and the play glyph crossfades on playback changes. Reduce motion, Windows animation preferences and high contrast take priority over the switch.

While the player is idle, a four-point star catches the rim of Play or Pause every 7–16 seconds and Stop every 20–40 seconds. Each flash stays in place as it fades. The next one appears at a different spot around the rim. Hovering or pressing either button lights up two opposite points in sequence and ends any sparkle on the other button.

The remaining buttons take turns in random order, sharing gaps between sparkles with the frame, volume knob and scrollbars. Covered or disabled controls skip their turn. Minimizing the player suspends the effects.

| Key | Action |
|---|---|
| Space | Play or pause outside a text field |
| Ctrl+O / Ctrl+Shift+O | Open files / folder |
| Ctrl+N / F2 | Create / rename a playlist |
| Ctrl+E / Ctrl+Q | Toggle editor / queue |
| Ctrl+Alt+B | Toggle button, volume, scrollbar and idle lighting effects |
| Ctrl+S / Ctrl+Shift+S | Save queue / save queue as a new playlist |
| Ctrl+F / Esc | Search the focused list / clear search or cancel scrubbing |
| Ctrl+↑ / Ctrl+↓ | Move selected tracks |
| Ctrl+Z / Ctrl+Y | Undo / redo in the focused list |
| Ctrl+← / Ctrl+→ | Previous / next |
| ← / → | Seek five seconds when outside a list, slider or text field |
| Enter / Delete | Activate / remove the selected row |
| F10 / F11 | Menu / video fullscreen |
| Alt+F4 | Close and checkpoint. There is no tray process. |

## Data and recovery

Profiles live in `%LOCALAPPDATA%\Emerald`. There is one writer per profile. The library, drafts, working queue and preferences are in `library.db`. SQLite can also use `library.db-wal` and `library.db-shm`. A clean close saves the current position when recall is enabled. Playback resumes only on request. Uninstall through Windows Installed apps. Removing the app leaves your profile and media intact.

Use **Settings → Back up library** to make a consistent `backup.db` in the profile. Copy that completed backup somewhere safe. To restore, close the player, preserve the entire existing profile folder under a different name, create a fresh Emerald folder, then place the backup there as `library.db`. Never separate a live database from its journal. A backup replaces the previous backup at that location. When saving fails, keep the app open, check disk space and profile permissions, then retry.

If the decoder stops, press Play to restart it or move to another track. Right-click an unavailable recording and choose **Locate file**. Check mute, volume and the output menu if the playback clock advances silently. Refresh the device list and reopen the menu if necessary. A system output change requests a pause. Unplug behavior still needs physical-device testing.

## Build and verification

Publishing builds a versioned copy and updates the usual portable launch path. If the old player is still running, close it and run `.\SyncPortable.ps1` to finish updating the portable copy.

Use 64-bit PowerShell 7 and the pinned .NET 10 SDK on Windows 11. The scripts prefer a workspace SDK at `.tools/dotnet`. A compatible Visual Studio can open `Emerald.slnx`. Restore uses NuGet and is the only application build step needing online package sources. Packaging also obtains the pinned Inno Setup compiler if absent.

```powershell
.\Build.ps1 -Configuration Release
.\Publish.ps1
.\artifacts\Release\Emerald.exe
.\Test.ps1 -Suite Fast
.\Test.ps1 -Suite Integration
pwsh -NoProfile -STA -File .\Tests\PlaylistDrop.ps1
pwsh -NoProfile -STA -File .\Tests\VideoWindow.ps1
pwsh -NoProfile -STA -File .\Tests\VideoPlayback.ps1
.\Test.ps1 -Suite Desktop
.\Tests\QueueClick.ps1
.\Test.ps1 -Suite AgentParity
.\Test.ps1 -Suite Security
.\Test.ps1 -Suite Performance
.\Test.ps1 -Suite Soak -Hours 8
.\Package.ps1 -Runtime win-x64
.\Tests\Extract.ps1
.\Test.ps1 -Suite Installed
.\Tests\Visual.ps1
.\Tests\Monitors.ps1
.\Tests\Monitors.ps1 -WidthsOnly
.\Tests\Monitors.ps1 -EdgesOnly
.\Tests\Ambient.ps1
```

Run the publishing step before testing the packaged executables. Integration generates original 10-second tones and 6-second videos with FFmpeg. The bridge tests use Python 3. The UI Automation tests need an unlocked desktop. Run the desktop, decoder, performance and long-duration tests in an isolated session. Run one suite at a time. Installed expects a default per-user install. The visual tests use ImageMagick. To compare against a local design image, run `.\Tests\Visual.ps1 -Reference 'C:\path\to\design.jpg'`. Without a reference, the tests still check the rendered layouts, transparency, columns and lighting. Results go to `artifacts/results`. The test and capture switches are reserved for isolated fixtures. Do not point them at production profiles.

To test Ctrl+Alt+B, run `.\Tests\Desktop.ps1 artifacts/Release/Emerald.exe -Shortcut` on an idle, unlocked test desktop. The script checks that the temporary player has focus before sending the shortcut. It verifies the change on the deck and again in the name field.

The visual tests also render the application icon from the player’s gem and play glyph. To regenerate the Windows icon after changing the artwork, run the following command with high contrast off, then rebuild and publish.

```powershell
magick artifacts/preview/app-icon.png -define icon:auto-resize=256,128,64,48,32,24,16 Player/Emerald.ico
```

The monitor test moves a temporary player to each connected display, toggles both panels in different orders and checks the position after restarting. It uses an isolated profile and leaves display settings unchanged. The widths test checks the outer edges, divider, stacked and hidden panels, maximize/restore and two restarts. The edges test checks click-through areas and resize grips with the temporary player in front.

The ambient test uses an isolated player with the Windows animation setting enabled. Leave the test window unobscured and the pointer still. Use `-InFront` to focus the temporary window if it starts behind another app. The test times two sparkles on the Play rim, checks for another glint between them and verifies 17 seconds without animation after switching the effects off.

The playlist drop test uses the FLAC and WAV fixtures from Integration and a fresh PowerShell process with .NET 10 or later. It sends drag events to an offscreen test window with an in-memory library and leaves the pointer in place.

The video window test checks the frame at three sizes, caption controls, resize borders, fullscreen and restore. The playback test exercises Play, Pause and Close, then checks that the same window stays fullscreen when an MP4 ends and an MKV opens. It checks Stop and a switch from WebM to audio-only playback. It captures the paused test window behind other windows without activating it.

For the queue click test, run Integration first to generate the tone fixture. Use an unlocked isolated desktop and leave the test player unobscured. The script temporarily positions the pointer over queue rows, restores it after each click, and captures the test window. Use the optional -PhysicalDrag switch on an idle, isolated desktop to test dragging a different track during playback.

## Local automation

Read [the client guide](Automation.md) before granting access. The player starts with state and control access disabled. The F10 menu allows observation, playback or editing for 30 minutes. An authorized local session trusts programs running as the interactive Windows user. Use only trusted clients. [Engineering notes](Architecture.md) describe the boundaries and limitations.
