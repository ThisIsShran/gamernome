# Gamernome

**The minimap metronome.** ![Gamernome logo](logo/gamernome-icon.png)

A tiny Windows app that plays a sound every few seconds to remind you to check your minimap. Pick how often, pick a sound, hit play and go back to your game.

Free, no install, no account and no internet needed.

## Download

1. Go to this repo's [Releases page](../../releases).
2. Download `Gamernome.zip` from the latest release.
3. Unzip it anywhere you like (Desktop, Documents or a games folder).

You need Windows 10 or 11. It uses the .NET Framework 4 that already comes with Windows.

The zip has `Gamernome.exe`, this README, a sample settings file and the license.

Every release is built straight from this repo's source by GitHub Actions (see [`.github/workflows/release.yml`](.github/workflows/release.yml)), not on anyone's PC. Each release lists the SHA-256 of the zip and comes with a `Gamernome.zip.sha256` file. To check your download, run this in PowerShell in the folder you saved it to and compare the result with the release page:

```powershell
Get-FileHash Gamernome.zip -Algorithm SHA256
```

## Run it

Double-click `Gamernome.exe`.

1. Set the interval in the middle of the circle. It's a whole number of seconds from 0 to 60 (10 by default). Zero pauses it.
2. Pick a sound on the left: Soft tick, Low pulse, Woodblock, Bell, Chime, Glass drop, Muted click or Warm gong. Hit **Test sound** to hear it.
3. Set the volume (0 to 500%, 375% by default). Over 100% boosts the sound with gentle limiting so it doesn't clip. Your Windows and headset volume still decide the final loudness.
4. Hit the play button under the number. The first beep comes after one full interval, then it repeats until you pause it.

The ring around the number counts down to the next beep. Minimize the window and it keeps going.

Every launch starts paused with voice off. Only one copy runs at a time: opening it again just brings the open window to the front.

## Controls

There are no global hotkeys. Everything is in the window:

- **Up and down arrows** next to the number (or the Up and Down keys while the number is selected) change the interval by 1.
- **Type a number** and press Enter to apply it. Esc puts the old number back.
- **Play / pause** button under the number.
- **Voice** button, right under Test sound, turns voice commands on or off (see below).

Changing the interval while it's running starts a fresh countdown.

## Voice commands and mic off

Click **Voice: off** (under Test sound) to turn it on. Then say:

- "metronome start"
- "metronome stop"

(They say "metronome" on purpose. It's a real word, so Windows recognizes it better than "Gamernome".)

It keeps listening after a stop, so you can start it again by voice. Click the voice button again to turn it off. Turning voice off (or closing the app) shuts down the recognizer and lets go of your microphone, so it's mic off by default every time you open it.

If it says **Mic unavailable**, check your default recording device and Windows Settings > Privacy & security > Microphone > "Let desktop apps access your microphone". The play button always works without voice.

Headphones help, since game sound coming out of speakers can confuse the recognizer.

## What the voice feature does

It uses the English speech recognizer that's built into Windows (the `System.Speech` library). Recognition happens on your PC. The app only listens for the two phrases above. It has no networking code at all, and it doesn't record or save your voice.

## Settings

The app saves your interval, volume and sound automatically in `metronome-settings.txt` next to `Gamernome.exe`. It's three lines:

```
10     <- seconds between beeps (0 to 60)
375    <- volume percent (0 to 500)
2      <- sound number (0 Soft tick, 1 Low pulse, 2 Woodblock, 3 Bell, 4 Chime, 5 Glass drop, 6 Muted click, 7 Warm gong)
```

The file holds only the three numbers, not the notes after the arrows. There's a ready-made copy in this repo as [`metronome-settings.sample.txt`](metronome-settings.sample.txt). You don't need it though. The app writes its own when you change something or close it.

## Windows might warn you

This app isn't code-signed (signing certificates cost money every year). Because of that, Windows SmartScreen may show **"Windows protected your PC"** the first time you run it, and some antivirus apps may flag it just because it's new and unsigned.

- Only run it if you downloaded it from the official [Releases page](https://github.com/ThisIsShran/gamernome/releases). Copies posted anywhere else aren't from me, even if they look the same.
- If you did, click **More info** and then **Run anyway**.
- The full source code is right here, so anyone can read it or build it themselves (see below).

What the code does and doesn't do:

- It doesn't read game memory.
- It doesn't open, inject into or hook the game process.
- It doesn't send keys or clicks to the game.
- It doesn't read or capture your screen.
- It doesn't connect to the internet.

It's a normal window that plays a sound on a timer and, only if you turn voice on, listens to your microphone through Windows' own speech recognizer. It hasn't been certified by any game maker, so if a game's rules ban this kind of helper, follow its rules.

## Build it yourself

You don't need to install anything. The build uses the C# compiler that ships with Windows.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Build.ps1
```

That runs the tests and then builds `dist\Gamernome.exe`. Use `-TestOnly` to just run the tests, or `-Icon` to redraw the icon first.

## What's in this repo

- `src\Core.cs`: the beat timing, voice command matching and sound generation (all sounds are generated in code, no audio files).
- `src\Services.cs`: sound playback and the voice listener.
- `src\App.cs`: the window and settings.
- `src\Tests.cs`: checks that run during the build.
- `src\IconBuild.cs`: draws the icon.
- `Build.ps1`: the build script.
- `logo\`: the icon files.
- `metronome-settings.sample.txt`: default settings.
- `.github\workflows\release.yml`: builds and publishes each release.
- `LICENSE`: the MIT license.

## License

MIT. Use it, change it and share it. See [`LICENSE`](LICENSE).
