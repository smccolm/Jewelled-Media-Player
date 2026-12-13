# Work log and acceptance
The workspace started empty on Windows build 26300 with .NET 9. The reference is design input only. Use a private .NET 10 SDK and local packages. Assume a single local user, trusted desktop, offline local files, quiet start, no file associations or example tracks in the real profile.

1. Open a real recording in a separate decoder process. Check transport, time, seek, video and shutdown.
2. Compare the rendered player with the Emerald reference. Exercise all four panel combinations.
3. Keep draft edits independent through playback, duplicate moves, save, conflict and recovery.
4. Exercise authorized automation and denial, including revisions and retries.
5. Package a self-contained x64 build. Check generated files and installed behaviour. Track incomplete release gates in the report.
