# Ava  •  آوا

A local music player for Windows 11 x64, written in C# with WinUI 3.

Open individual songs or a folder to replace the queue and start listening.
Ava reads artist and album tags, samples the cover to tint the window,
and keeps playback running when you switch to the always-on-top mini player.

## Build

Use Windows 11 x64, Visual Studio 2022 17.12 or later with WinUI application
development, Windows SDK 10.0.22621 or newer, and the .NET 8 SDK.

```powershell
dotnet publish Ava.csproj -c Release -p:Platform=x64 -r win-x64 -o publish
.\publish\Ava.exe
```

Keep the publish folder together. GitHub Actions runs the same command on
Windows and uploads the self-contained folder as **Ava-win-x64** on success.
Extract the full artifact before launching Ava.exe.

## Listening

- **Open folder** reads the immediate directory. Use **Open files** for a custom selection.
- MP3, FLAC, WAV, M4A, AAC and WMA playback depends on installed Windows codecs.
- Click a queue entry to play it. Drag the timeline to seek.
- Use the top-right mini player button to pin playback controls above other windows.
  The rightmost mini player button restores the full view.
- Music stays on disk. The queue lives for the current session.

## Manual checks

Play two tracks with different covers, switch rapidly between them, then play
a file without art. Check the title, thumbnail and tint stay in sync. Seek,
pause, switch views and resume. Check automatic advancement, volume and
picker cancellation. Test at 100% and 150% display scaling.
