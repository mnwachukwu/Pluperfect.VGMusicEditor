# Task board

What this repository still owes. A task is added when it is asked for and deleted once it is done.

## The queue

1. **A release CI** on a version tag, attaching the offline installer that Pluperfect.Installer makes: *"we also need to consider a release ci"*

## Decisions that still bind

- **`out` sits beside the tracks**, in the folder the track came from: *"beside the tracks is okay"*. Binds the editor.
- **A name already in `out` is asked about before it is overwritten**: *"ask first"*. Binds the editor.
- **Marks survive closing the app, in a small file per track under `out/marks`**: *"they should, and a small file per track is fine. can it go in /out/marks or something, though?"* Binds the editor.
- **MP3 and WAV in, OGG out**: *"they can be wavs. Let's be safe and accept mp3 and wav input and put out oggs."* PokéStory's sound effects will be OGG as well, in a `sounds` folder beside `music`. Binds the editor.
- **A release is built on a version tag**: *"Do it on a version tag, since this tool is public/open source"*. Binds the release CI.
- **A release is an offline installer from `D:\Repos\Pluperfect.Installer`**, the generic installer this tool is the first user of: *"let's build an installer (separate project) to zip it in. We have large pieces of it done for pokestory already, so we can reuse a lot of that stuff. No online installs, just the offline installer, but a way to control the install experience."* Binds the release CI.
- **The loop tags are the game's**: `LOOPSTART` and `LOOPLENGTH`, in sample frames, measured after the trim. PokéStory reads them in `Mirage.Shared.MusicFile.LoopRegion`, which also takes `LOOPEND`. Binds the editor.
