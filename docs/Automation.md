# Local automation v1

Start the player and choose **F10 → Automation access**. Choose **Observe** to read state, **Control playback** to include transport and video controls, or **Control and edit** to include playlist, layout, settings and window changes. The final option also lets the owner use **Share files for import** to stage recordings. The grant lasts 30 minutes. Click **Agent on ×** to revoke it early. Closing the player clears all access and staged IDs. The CLI and bridge must be beside the running player.

The scope is the current user session. Any program able to run those executables in your session can exercise the current grant. Keep automation disabled unless you trust the other programs and clients in your session. No credentials belong in commands or MCP configuration. An external client may forward results to an online provider.

## PowerShell

```powershell
$cli = (Resolve-Path '.\artifacts\Release\Emerald.Cli.exe').Path
& $cli actions list --json
& $cli actions describe --id queue.move --json
& $cli access status --json
& $cli access request --json
& $cli state get --json
```

The request signals the owner to use the player menu. It cannot grant access. Exit 0 means completed, 1 indicates an operation error and 2 indicates invalid CLI syntax. Commands that change state require the latest session revision and a fresh retry key. Use a new key for each distinct intent.

```powershell
function Invoke-JewelledAction([string]$Action,[hashtable]$Fields) {
    $snapshot = (& $cli state get --json | ConvertFrom-Json).result
    $key = [guid]::NewGuid().ToString('N')
    $request = @{
        version=1
        requestId=[guid]::NewGuid().ToString('N')
        action=$Action
        expectedRevision=$snapshot.revision
        idempotencyKey=$key
        args=$Fields
    }
    $request | ConvertTo-Json -Depth 6 -Compress | & $cli invoke --stdin --json
}
Invoke-JewelledAction 'layout.set' @{editorVisible=$false;queueVisible=$true}
Invoke-JewelledAction 'playback.play' @{}
& $cli playback wait --state playing --timeout-ms 5000 --json
Invoke-JewelledAction 'playback.seek' @{positionMs=72000}
& $cli state get --json
```

Use `Invoke-JewelledAction 'layout.set' @{mainWidth=620;playlistWidth=510}` to set the two preferred panel widths. They exclude the margins and center divider. The minimums are 438 DIPs for the player and 348 for the left Playlists panel. `state.get` returns these preferences as `layout.mainWidth` and `layout.playlistWidth`. The rendered widths appear in `deckWidth`, `editorWidth` and `queueWidth` under `layout`. The flag `sideBySide` indicates whether Playlists is on the left. A stacked editor inherits the deck width.

Use `Invoke-JewelledAction 'layout.set' @{lengthWidth=120}` to widen the Length column. The preferred width in `state.get` is `layout.lengthWidth`. It accepts 72–240 DIPs and defaults to 95. Narrow windows temporarily constrain the displayed width to preserve room for titles.

For an edit, inspect the intended revision once and submit **that revision**. The helper above takes a new read each time, which is appropriate for basic transport commands. An occurrence-specific example follows.

```powershell
$r = (& $cli state get --json | ConvertFrom-Json).result
$copy = $r.queue.rows | Group-Object mediaId | Where-Object Count -ge 2 | Select-Object -First 1
if (!$copy) { throw 'No repeated recording on this page' }
$move = @{
   version=1
   requestId=[guid]::NewGuid().ToString('N')
   expectedRevision=$r.revision
   idempotencyKey=[guid]::NewGuid().ToString('N')
   action='queue.move'
   args=@{
      occurrenceIds=@($copy.Group[1].occurrenceId)
      beforeOccurrenceId=$r.queue.rows[0].occurrenceId
   }
} | ConvertTo-Json -Depth 6 -Compress
$move | & $cli invoke --stdin --json
& $cli state get --json
```

On lost acknowledgement, repeat the same payload with the same key. A replay acknowledgement means the key has been seen in the active grant. Verify final state. On revision conflict, read again, confirm the same target occurrence still exists, and issue a fresh request with a new key. Queue saves refuse a changed source version. Use queue.saveAs with a new name to preserve both. Loading a playlist over unsaved changes requires an explicit decision. Save first, or use decision=discard only when the owner authorized losing those changes.

## MCP stdio

In a copy of [mcp.example.json](mcp.example.json), replace the example path with the full path to `Emerald.Mcp.exe` beside the player you run. For an installed copy, use the absolute path under the Windows user's LocalAppData Programs folder. Register that configuration with a trusted client, then enable a tier in the player. Remove the configuration and revoke access to disconnect.

1. Initialize the server, send the initialized notification and call tools/list. The client test negotiated 2025-06-18 with the official C# SDK. Tools use an underscore in place of the period. Inspect `actions_describe` with `{"id":"queue.move"}`.
2. Call `state_get` and `media_list`. After the owner stages files, pass an array of their mediaIds to `media_add`, with target set to editor or queue. Mutation fields include expectedRevision and idempotencyKey at the top level of the tool arguments.
3. Call `playback_play`, then `state_wait` with `{"state":"playing","timeoutMs":5000}`. Inspect currentOccurrenceId, positionMs and playbackGeneration.
4. Make a move with an obsolete expectedRevision and observe revision_conflict. Read a fresh snapshot, re-evaluate the intended move, then use a new key and the current revision. Repeat the identical call once. The response indicates replay and a state read shows a single edit.
5. Revoke via the player. A new state read should fail with permission_denied. Removing the bridge does not close the player.

`Tests/agent.py` contains the executable stdio and CLI walkthrough, with explicit assertions against both transports. Run it via `Test.ps1 -Suite AgentParity`. The test uses a preauthorized isolated fixture. No external AI service is involved.

For an independent trial, ask a client to discover the operations, start Night Drive from staged recordings, create and reorder Daylight during playback, append two entries, move only the second copy of a repeated song, save Night Drive, then restore the panes and verify both orders after restart. This separate trial has not been run.

See the [catalogue](actions.v1.json) for schemas and the locally generated `artifacts/results/actions.csv` for observations. The grant scopes are cumulative. Public covers discovery and access status, observe covers state, playback covers transport, and edit covers remaining operations. Event history contains recent agent mutations, not the entire player event stream. The API does not cover every desktop function.
