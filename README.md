<p align="center">
  <img src="transparentkbotlogo.png" width="180" alt="kBot"/>
</p>

<h1 align="center">kBot</h1>
<p align="center"><b>Human-like precision. Effortless macroing.</b></p>

kBot is a Windows macro recorder, editor and playback engine for mouse and keyboard automation. Record yourself once, then edit the result step by step - or script a macro by hand. Playback moves the cursor along humanlike, physics-based paths instead of teleporting, with randomised timing and click positions.

It is a single self-contained `kBot.exe` written in C# (WinForms, .NET Framework), with a dark red/grey UI, a built-in Guide and a motion visualiser.

## Features

- **Record & replay** - mouse moves, clicks, wheel and keyboard with per-event timing. F9 records, F10 plays, F11 stops. Input over the kBot window is ignored; held keys are released on stop.
- **Fully editable steps** - change type, delay, coordinates, box, key, colour or text of any step; add, duplicate, delete, reorder. 50-step undo (`Ctrl+Z`) and a confirmation before clearing.
- **Rich step types** - `click`, `move`, `mdown`, `mup`, `wheelup/down`, `keydown/up`, `key`, `text`, `delay`, `pixel`, `find`, `findimg`, `ifimg` / `else` / `endif`, `repeat_start` / `repeat_end`.
- **Humanlike movement** - a motor-control engine (Fitts's-law planning, minimum-jerk transport, correlated noise, corrective submovements) with several models and profiles. The **Motion Lab** visualises trajectories, velocity/acceleration/jerk graphs and compares models side by side.
- **Repeat blocks** - nestable loops with a fixed or random count; the step list shows the chosen count and current pass live, e.g. `2-5 (Repeat 3 / 5)`.
- **Randomness** - delay ranges (`300-800`), ±px click jitter, ±ms timing jitter, box-targeted clicks that land on a random point inside a captured rectangle.
- **Pixel & image aware** - pick a colour, wait for it, or search a region for a colour or a captured image and click it. Configurable pixel-scan interval.
- **kBot Windowed Instance** - a 1280x720 box that hooks any app window inside it, borderless and forced to that exact resolution. It behaves like a normal window (taskbar, minimizable, background-able) and releases the app cleanly on detach.
- **Cursor trail** - an optional rainbow-cycling dot with a long rainbow tail at the cursor, sampled at 250 Hz. Handy when the real cursor is invisible (remote desktop, recordings, fullscreen games). It hides itself while kBot reads the screen.
- **Guide** - every feature documented in a sectioned, illustrated help window.
- **Plain-text macros** - `.kbot` files are one readable line per step; old `.kmr` files still open. A sidebar lists recent macros and every macro/script under the app folder.

## Hotkeys

| Key | Action |
| --- | --- |
| `F2` | Capture the mouse position into X/Y |
| `F3` | Lock the colour under the cursor into the key field |
| `F9` | Start / stop recording |
| `F10` | Play the macro |
| `F11` | Stop playback |
| `Ctrl+Z` | Undo the last step change |
| `Esc` | Cancel picking / box selection, stop playback, or close kBot |

## Getting started

1. Grab `kBot.exe` (or build it, see below) and keep `kBot.ico`, `transparentkbotlogo.png`, `kbotlogo.png` and the `kbot artzz` folder next to it.
2. Run `kBot.exe` (use `kBot.exe --no-splash` to skip the boot splash).
3. Press **F9**, do something with the mouse/keyboard, press **F9** again.
4. Press **F10** to replay it - or edit the steps first.

> If recording captures nothing, run the game/app and kBot at the same privilege level (both normal, or both as administrator).

## Build from source

Requires Windows with .NET Framework 4.x - no SDK needed, it uses the C# compiler that ships with Windows.

```powershell
.\kBotSharp\build.ps1
```

This produces `kBot.exe` in the repository root. `kBotSharp\kBot.csproj` also opens in Visual Studio / MSBuild if you prefer.

## Test

```powershell
# logic tests (macro IO, key map, colour search, player, ...)
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:exe /out:kBotSharp\tests\TestHarness.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:kBot.exe kBotSharp\tests\TestHarness.cs
Copy-Item kBot.exe kBotSharp\tests\kBot.exe
.\kBotSharp\tests\TestHarness.exe
Remove-Item kBotSharp\tests\kBot.exe

# GUI smoke test (drives the real app through Win32 messages)
powershell -ExecutionPolicy Bypass -File .\kBotSharp\tests\gui_smoke.ps1

# visual checks (screenshots, guide window, box overlay)
powershell -ExecutionPolicy Bypass -File .\kBotSharp\tests\ui_visual.ps1
```

## Project layout

```
kBot.exe                  compiled app (built by kBotSharp\build.ps1)
kBot.ico                  app / window icon
transparentkbotlogo.png   header logo
kbotlogo.png              mascot
kbot artzz\               illustrations for the Guide
kBotSharp\
  build.ps1               build script (csc.exe, no SDK required)
  kBot.csproj             Visual Studio / MSBuild project (optional)
  MOTOR_ENGINE.md         design notes for the movement engine
  src\
    Program.cs            entry point, DPI setup, splash
    MainForm.cs           main window
    Player.cs             playback engine (thread, repeat blocks, abort)
    Step.cs               step model + helpers
    GlobalHooks.cs        low-level mouse/keyboard hooks
    InputSender.cs        SendInput mouse/keyboard output
    HumanMouse.cs         legacy organic cursor movement
    Motor\                motor-control simulation engine
    ScreenSearch.cs       pixel lookup / region search
    ImageSearch.cs        template matching
    MacroIO.cs            .kbot files, recent list, sidebar scan
    Theme.cs              colours, fonts, DPI helpers
    Native.cs             P/Invoke layer
    KeyMap.cs             key names <-> virtual keys
    UI\                   dialogs, overlays, Motion Lab, Guide, ...
  tests\                  logic tests + GUI/visual test scripts
```

## Macro format

`.kbot` files are plain text, one step per line:

```
type|x|y|key|delay|x2|y2|hold
```

```
click|512|384|left|250|0|0|80-120
delay|0|0||500-1200|0|0|
key|0|0|space|100|0|0|
pixel|512|384|E53935|5000|0|0|
```

- `delay` may be a single number or a `min-max` range in milliseconds.
- `x2`/`y2` define the click/search box (`0 0` = use exactly `x`,`y`).
- `hold` is the optional mouse-button hold range for clicks.
- Lines starting with `;` are comments; unknown lines are skipped on load.

## Notes

- Windows only. Coordinates are screen coordinates; the UI is DPI-aware.
- No installation, no accounts, no cloud - macros and settings stay on your machine.
- Use it responsibly: automating online games or other services may violate their terms of service.
