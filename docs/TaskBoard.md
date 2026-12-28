# Task board

What this repository still owes. A task is added when it is asked for and deleted once it is done.

## The queue

1. **A release CI** on a version tag, attaching the offline installer that Pluperfect.Installer makes: *"we also need to consider a release ci"*
2. **Waiting on Matt: the installer options only he can give**, each one field in `VGMusicEditor.installer`, which Pluperfect Installer opens: *"whatever waits on me should be listed so I can get to it whenever I get a free moment"*
   - An icon, a 256 by 256 PNG: `look.icon`. The app has none.
   - A publisher name: `app.publisher`.
   - An accent color: `look.accent`. The waveform's blue, `#4FC3F7`, is the only color the app has.
   - The installers' file name: `output.fileName`. Today it is the app id, so `vgmusiceditor-1.0.0-win-x64-Setup.exe`.
   - Whether the editor opens `.mp3` and `.wav` files from the file manager: `fileTypes`. The editor would also need to open a file it is started with.

## Decisions that still bind

- **`out` sits beside the tracks**, in the folder the track came from: *"beside the tracks is okay"*. Binds the editor.
- **A name already in `out` is asked about before it is overwritten**: *"ask first"*. Binds the editor.
- **Marks survive closing the app, in a small file per track under `out/marks`**: *"they should, and a small file per track is fine. can it go in /out/marks or something, though?"* Binds the editor.
- **MP3 and WAV in, OGG out**: *"they can be wavs. Let's be safe and accept mp3 and wav input and put out oggs."* PokéStory's sound effects will be OGG as well, in a `sounds` folder beside `music`. Binds the editor.
- **A release is built on a version tag**: *"Do it on a version tag, since this tool is public/open source"*. Binds the release CI.
- **A release is an offline installer from `D:\Repos\Pluperfect.Installer`**, the generic installer this tool is the first user of: *"let's build an installer (separate project) to zip it in. We have large pieces of it done for pokestory already, so we can reuse a lot of that stuff. No online installs, just the offline installer, but a way to control the install experience."* Binds the release CI.
- **Installers for Windows, Linux, and macOS** (`win-x64`, `linux-x64`, and `osx-x64`), unsigned for v1. Matt chose both, 28 Dec 2026. Binds the release CI.
- **No release until Pluperfect.Installer's authoring app is built**, so the first release builds from its project file. Matt chose *"Wait for the authoring app"*, 28 Dec 2026. Binds the release CI.
- **The installer turns on every option Pluperfect.Installer has**: *"All of it"*, 28 Dec 2026. The theme is Dark, the app's own. Binds the release CI.
- **The README says how to open an unsigned installer** past SmartScreen and Gatekeeper: *"sure (for now) I'll get signed later."* Binds the README until the installers are signed.
- **The loop tags are the game's**: `LOOPSTART` and `LOOPLENGTH`, in sample frames, measured after the trim. PokéStory reads them in `Mirage.Shared.MusicFile.LoopRegion`, which also takes `LOOPEND`. Binds the editor.
