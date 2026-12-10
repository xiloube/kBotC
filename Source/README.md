# kBot (C# edition)

A C# WinForms recreation of the kBot AutoHotkey macro recorder (`..\kBot.ahk`), built with the
.NET Framework compiler that ships with Windows.

## Features

Same feature set as the AHK version:

- **Recording** - mouse moves, left/right/middle clicks, wheel and keyboard, with per-event timing;
  input over the kBot window is ignored; held keys/buttons are flushed on stop.
- **Playback** - faithful timing, loop count or infinite, step highlight, `HH:MM:SS:MS` loop timer
  and a LOOP TIMES log, abort with F11.
- **Humanlike mouse movement** - organic path: ballistic phase easing out, corrective movements,
  drifting noise + hand tremor damped near the target, small settle; drags move while held.
  *Move speed* accepts a range (e.g. `0.6-1.8`) to randomise the speed per move.
- **Motor-control engine** (new) - a four-dimensional (position / velocity / acceleration / jerk)
  movement simulation: Fitts's-law planning, minimum-jerk transport, correlated stochastic
  variation, corrective submovements and overshoot, configurable profiles (Precise / Relaxed /
  Fast / Careful), a trajectory validator and the **Motion Lab** visualizer with velocity /
  acceleration / jerk graphs, timeline, model comparison and playback. The old organic mover is
  kept as a fallback. See `MOTOR_ENGINE.md`.
- **Step editor** - type, delay (`300-800` = random range), X/Y, box X2/Y2, key/colour/text,
  Add / Save / Delete / Up / Down / Duplicate, quick add `+ Click`, `+ Wait`, `+ Key`, `+ Find`.
- **Step dialog** (double-click / right-click a step) - change type, coordinates, wait + random
  extra, per-step `Repeat N to M`.
- **Repeat blocks** - *Start repeat* / *End repeat* markers (fixed or random count, nestable).
- **Randomness** - *Random value* (±px on clicks, ±ms on delays), *Timing +/-* on every delay,
  box-targeted clicks pick a random point.
- **Pixel aware** - *Pick Pixel* mode, F3 colour lock, pixel waits (whole box search) and
  colour find-and-click (`find`).
- **Position tools** - F2 captures the cursor position; *Set Box* drags a rectangle on screen.
- **Files** - `.kbot` text macros (same format as the AHK version, `.kmr` still opens),
  sidebar with recent macros + every `.kbot`/`.kmr`/`.ahk` under the app folder.
- **Hotkeys** - F2 position, F3 colour, F9 record, F10 play, F11 stop.
- **Boot splash** - animated phrases, progress bar, logo; capped at ~5 seconds.

## Layout

```
kBotSharp/
  build.ps1            build script (csc.exe, no SDK needed)
  kBot.csproj          Visual Studio / MSBuild project (optional)
  src/
    Program.cs         entry point, DPI setup, splash
    Native.cs          P/Invoke layer
    Theme.cs           colours, fonts, DPI scaling helpers
    KeyMap.cs          key names <-> virtual keys / scan codes
    Step.cs            macro step model + helpers
    MacroIO.cs         save/load .kbot files, recent list, sidebar scan
    ScreenSearch.cs    pixel colour lookup and region search
    HumanMouse.cs      organic cursor movement
    InputSender.cs     SendInput mouse/keyboard output
    GlobalHooks.cs     low-level mouse/keyboard hooks (recording, picking)
    Player.cs          playback engine (thread, repeat blocks, abort)
    MainForm.cs        the main window
    Motor/             motor-control simulation engine (see MOTOR_ENGINE.md)
    UI/
      DarkControls.cs  dark ComboBox / ListBox / step list
      SplashForm.cs    boot splash
      StepDialog.cs    edit-step dialog
      KeyDialog.cs     keyboard input picker
      PromptForm.cs    small input prompt
      HelpForm.cs      kBot Guide
      BoxOverlay.cs    full-screen box selector
      TrajectoryVisualizerForm.cs  Motion Lab (trajectory / graphs / playback)
  tests/
    TestHarness.cs     logic tests (macro IO, key map, colour search, player)
    gui_smoke.ps1      drives the real app via Win32 messages
    ui_visual.ps1      screenshots + box overlay / guide checks
```

## Build

```powershell
.\kBotSharp\build.ps1
```

Output: `kBot.exe` in the repository root (next to `kBot.ahk`, sharing its macros and
`kBot-recent.ini`). The build script uses `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`,
so only .NET Framework 4.x is required - no .NET SDK.

`kBot.exe --no-splash` skips the boot splash (handy for tests).

## Test

```powershell
# logic tests
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:exe /out:kBotSharp\tests\TestHarness.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:kBot.exe kBotSharp\tests\TestHarness.cs
Copy-Item kBot.exe kBotSharp\tests\kBot.exe
.\kBotSharp\tests\TestHarness.exe
Remove-Item kBotSharp\tests\kBot.exe

# GUI smoke test (buttons, playback, recording toggle)
powershell -ExecutionPolicy Bypass -File .\kBotSharp\tests\gui_smoke.ps1

# visual test (screenshots, guide window, box overlay)
powershell -ExecutionPolicy Bypass -File .\kBotSharp\tests\ui_visual.ps1
```
