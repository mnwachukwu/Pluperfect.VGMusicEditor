# Pluperfect.VGMusicEditor

[![Build](https://github.com/mnwachukwu/Pluperfect.VGMusicEditor/actions/workflows/build.yml/badge.svg)](https://github.com/mnwachukwu/Pluperfect.VGMusicEditor/actions/workflows/build.yml)
[![Release](https://github.com/mnwachukwu/Pluperfect.VGMusicEditor/actions/workflows/release.yml/badge.svg)](https://github.com/mnwachukwu/Pluperfect.VGMusicEditor/actions/workflows/release.yml)

Turns MP3, WAV, and OGG files into looping OGG Vorbis tracks for games: trim the dead air, mark where the loop
starts and ends, hear the seam, and export.

| | |
|---|---|
| `src/Pluperfect.VGMusicEditor` | The Avalonia app, with OpenAL playback |
| `src/Pluperfect.VGMusicEditor.Audio` | Reading, trimming, loop tags, marks files, and OGG export |
| `tests/Pluperfect.VGMusicEditor.Tests` | NUnit tests for the audio library |

## Installing

Download the installer for your computer from [Releases](https://github.com/mnwachukwu/Pluperfect.VGMusicEditor/releases).
The installers are not signed yet, so Windows and macOS warn before opening one.

| Computer | Installer | Opening it |
|---|---|---|
| Windows | `vgmusiceditor-<version>-win-x64-Setup.exe` | When Windows says it protected your PC, choose **More info**, then **Run anyway**. If the browser holds the download, choose **Keep**. |
| macOS | `vgmusiceditor-<version>-osx-x64-Setup.tar.gz` | Open it to get `VG Music Editor Setup.app`, and open that. When macOS says it cannot check the app, choose **Done**, then open **System Settings → Privacy & Security** and choose **Open Anyway** beside its name. On macOS 14 or earlier, Control-click the app and choose **Open** instead. |
| Linux | `vgmusiceditor-<version>-linux-x64-Setup.tar.gz` | Extract it and run `vgmusiceditor-Setup`. |

It installs for you alone, with no administrator. To uninstall, use Installed apps on Windows, or open the
installer again and choose **Uninstall**.

## Using it

1. **Open Track** for one file, or **Open Folder** for every MP3, WAV, and OGG in a folder and the folders in it,
   listed by their path from that folder. The `out` folders are left out. An OGG with loop tags opens with its loop
   marked.
2. Click or drag on the waveform to move the play position, or type a time such as `1:05.250` or `65.25` and press
   **Go To**. Scroll to zoom; scroll with Shift held, drag with the right button, or use the bar under the waveform
   to move along. The waveform keeps the play position centered until it is moved along by hand; **Recenter**, in
   its corner, follows it again, and so does clicking on the waveform. The bar under the waveform marks the trim
   and the loop in their colors and darkens each cut between its red edges; while the view is not following, it
   marks the play position in white too. With the thumb centered on a mark, that line is centered in view. The
   time line above the waveform labels the part in view. Click the time above it to copy the time.
3. **Set Trim Start** and **Set Trim End** mark the edges of what is kept; once set, a red trim line can be dragged
   to move it. **Set Cut Start**, then **Set Cut End**, cut a stretch out of the middle, joining the audio either
   side; mark as many as needed. A cut is darkened, with dashed red edges. Drag an edge to move it, or double-click
   it to remove that cut; **Clear Cuts** removes them all. **Set Loop Start** and **Set Loop End** mark the part
   that repeats, outside any cut. Drag a green loop line to shift it, or double-click it to clear it. **Clear Loop
   Start**, **Clear Loop End**, and **Clear Loop** clear one loop mark or both. A dragged line stops at any line it
   meets. Past the loop end is shaded gray: the game never plays it, and the export leaves it out.
4. **Play** plays the whole file, and the same button stops it. With **Preview** ticked it plays the track as
   trimmed, starting and stopping at the trim marks and skipping the cuts. With **Loop** ticked it stops at the loop
   end; from where it stops, it starts over. With **Repeat** ticked it goes round instead, continuing from the loop
   start, or from where playing starts without a loop, the way the game will. **Rewind** puts the play position at
   0:00, or at the trim start with **Preview** ticked. **Hear the Seam** starts three seconds short of where playing
   stops; tick **Repeat** to hear it go round.
5. **Export OGG** writes the kept part of the track, through the loop end. An OGG with no trim and no cuts keeps its
   audio as it is, past the loop end included, and takes only the new loop tags; any other is encoded again.

| Output | Where |
|---|---|
| The OGG | `out\<track>.ogg`, beside the source file; it asks before replacing one |
| The marks | `out\marks\<track>.<ext>.json`, read again when the track is opened |

## Loop tags

An export with a loop carries two Vorbis comments, both in sample frames counted from the start of the
exported file:

| Tag | Value |
|---|---|
| `LOOPSTART` | The first frame of the loop |
| `LOOPLENGTH` | The number of frames in the loop |

A file without them loops whole. An OGG opened with `LOOPEND` in place of `LOOPLENGTH` is read the same way, as
the frame after the loop's last.

## Building

```bash
dotnet build Pluperfect.VGMusicEditor.slnx
```

## Releasing

A tag such as `v1.0.0` runs `release.yml`, which makes offline installers for Windows, Linux, and macOS with
[Pluperfect.Installer](https://github.com/mnwachukwu/Pluperfect.Installer) and attaches them to a GitHub
release. `VGMusicEditor.installer` is the installers' project: open it in Pluperfect Installer to change
what they install and how they look.

To make them here, with Pluperfect.Installer checked out beside this repository, publish the setup programs
once:

```bash
dotnet msbuild D:\Repos\Pluperfect.Installer\build\Dist.proj -t:Setups
```

Then publish the editor for each platform into `artifacts\<platform>`, and make the installers:

```bash
foreach ($rid in 'win-x64', 'linux-x64', 'osx-x64') { dotnet publish D:\Repos\Pluperfect.VGMusicEditor\src\Pluperfect.VGMusicEditor\Pluperfect.VGMusicEditor.csproj -c Release -r $rid --self-contained -p:Version=1.0.0 -p:DebugType=none -o "D:\Repos\Pluperfect.VGMusicEditor\artifacts\$rid" --nologo }
```

```bash
dotnet run --project D:\Repos\Pluperfect.Installer\src\Pluperfect.Installer.Cli -c Release -- build D:\Repos\Pluperfect.VGMusicEditor\VGMusicEditor.installer --version 1.0.0 --setup D:\Repos\Pluperfect.Installer\artifacts\setup
```

They land in `artifacts\dist`.

## Licenses

MIT, in [`LICENSE`](LICENSE). It takes in these packages directly:

| Package | License |
|---|---|
| [Avalonia](https://github.com/AvaloniaUI/Avalonia), with `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, and `Avalonia.Fonts.Inter` | MIT |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | MIT |
| [NLayer](https://github.com/naudio/NLayer) | MIT |
| [OggVorbisEncoder](https://github.com/SteveLillis/.NET-Ogg-Vorbis-Encoder) | MIT |
| [NVorbis](https://github.com/NVorbis/NVorbis) | MIT |
| [MonoGame.Library.OpenAL](https://github.com/MonoGame/MonoGame.Library.OpenAL), a build of [OpenAL Soft](https://github.com/kcat/openal-soft) | OpenAL Soft is LGPL-2.0; the package's license file covers portions under BSD-3-Clause |
| NUnit, NUnit3TestAdapter, and NUnit.Analyzers, in the tests | MIT |
| Microsoft.NET.Test.Sdk, in the tests | MIT |
