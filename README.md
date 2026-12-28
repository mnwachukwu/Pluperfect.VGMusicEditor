# Pluperfect.VGMusicEditor

[![Build](https://github.com/mnwachukwu/Pluperfect.VGMusicEditor/actions/workflows/build.yml/badge.svg)](https://github.com/mnwachukwu/Pluperfect.VGMusicEditor/actions/workflows/build.yml)

Turns MP3 and WAV files into looping OGG Vorbis tracks for games: trim the dead air, mark where the loop
starts and ends, hear the seam, and export.

| | |
|---|---|
| `src/Pluperfect.VGMusicEditor` | The Avalonia app, with OpenAL playback |
| `src/Pluperfect.VGMusicEditor.Audio` | Reading, trimming, loop tags, marks files, and OGG export |
| `tests/Pluperfect.VGMusicEditor.Tests` | NUnit tests for the audio library |

## Using it

1. **Open Track** for one file, or **Open Folder** for every MP3 and WAV directly in a folder.
2. Click the waveform to move the play position. Scroll to zoom; scroll with Shift held, or drag with the right
   button, to move along.
3. **Set Trim Start** and **Set Trim End** cut the track at the play position. **Set Loop Start** and **Set Loop
   End** mark the part that repeats.
4. **Play** plays the intro and then the loop, the way the game will. **Hear the Seam** starts three seconds
   before the loop's end.
5. **Export OGG** writes the trimmed track.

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

A file without them loops whole.

## Building

```bash
dotnet build Pluperfect.VGMusicEditor.slnx
```

## Licenses

MIT, in [`LICENSE`](LICENSE). It takes in these packages directly:

| Package | License |
|---|---|
| [Avalonia](https://github.com/AvaloniaUI/Avalonia), with `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, and `Avalonia.Fonts.Inter` | MIT |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | MIT |
| [NLayer](https://github.com/naudio/NLayer) | MIT |
| [OggVorbisEncoder](https://github.com/SteveLillis/.NET-Ogg-Vorbis-Encoder) | MIT |
| [NVorbis](https://github.com/NVorbis/NVorbis), in the tests | MIT |
| [MonoGame.Library.OpenAL](https://github.com/MonoGame/MonoGame.Library.OpenAL), a build of [OpenAL Soft](https://github.com/kcat/openal-soft) | OpenAL Soft is LGPL-2.0; the package's license file covers portions under BSD-3-Clause |
| NUnit, NUnit3TestAdapter, and NUnit.Analyzers, in the tests | MIT |
| Microsoft.NET.Test.Sdk, in the tests | MIT |
