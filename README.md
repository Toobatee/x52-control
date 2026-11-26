# X52 Control

**A better replacement for Logitech's Saitek X52 H.O.T.A.S. software on Windows:** response curves and deadzones that work in every game, a live throttle display (MFD), smooth ministick mouse control, and a live input view. It's one small .exe, with no installer and no admin rights needed.

![Curve editor](docs/curves.png)

## Why

The X52's Logitech software is dated and awkward. It has no response curves, barely uses the throttle's display, and its tray apps can fight over your settings. But the Logitech **kernel driver** underneath is quite capable: it already contains a curve engine, shift layers, an MFD driver and a USB command channel. X52 Control keeps that driver and replaces everything above it.

Because the curves run *inside the driver*, every game sees them, with no vJoy, virtual joystick or input remapper.

## Features

- **Response curves and deadzones** for stick X/Y, twist, throttle, both rotaries and the slider
  - Curvature, center and edge deadzones, output limit, one-click presets, or custom points you drag.
  - **Separate curves per mode** (the throttle's mode dial) and **while the pinkie is held**, for example a gentler pitch curve for landing.
  - A live marker shows where your stick is on the curve, and changes apply while you drag.
- **Throttle display (MFD)**
  - 3 lines of your own text with live values: throttle %, mode, time, date, axis positions and more.
  - Backlight and button LED brightness.
  - The display's clock, two extra time zones and the date, kept in sync with your PC.
  - A "SHIFT" indicator while the pinkie is held.
- **Smooth ministick mouse and scroll wheel**: adjustable speed, a precision curve, eased movement, smooth scrolling and a reverse option. Logitech's coarse driver mouse is still available as "Classic".
- **Live input view** of every axis, hat and button, as games see them.
- **Profiles**: switch from the window or the tray icon, and import or export them.
- **Runs quietly in the tray**: it re-applies your profile when the stick is replugged or another program overwrites it, and it can start with Windows.

| Live input | Display | Mouse |
|---|---|---|
| ![Live input](docs/live.png) | ![Display](docs/display.png) | ![Mouse](docs/mouse.png) |

## Compatibility

| | |
|---|---|
| **Tested** | Saitek / Logitech **X52 H.O.T.A.S.** (USB `06A3:075C`), Logitech driver 8.0.116.0, Windows 11 |
| **Should work, untested** | Original X52 (`06A3:0255`) and X52 Pro (`06A3:0762`). X52 Pro LED colors aren't supported yet. Please [open an issue](../../issues) with how it goes. |
| **Requires** | Windows 10 or 11 (64-bit) with Logitech's X52 driver package installed, which provides the kernel driver. .NET Framework 4.x is already part of Windows. |
| **Not for** | X56, X55, X65F or other Saitek / Logitech sticks. They use different hardware and drivers. |

## Install

1. **Install Logitech's X52 driver** if you haven't already. On [Logitech support](https://support.logi.com), search for *X52 H.O.T.A.S.* (or *X52 Professional* for the Pro) and download the software from its **Downloads** page. Keep it installed: X52 Control needs its drivers.
2. Download **`X52Control-<version>-win-x64.zip`** from the [latest release](../../releases/latest) and extract it anywhere, for example `C:\Tools\X52Control`.
3. Run **`X52Control.exe`**.
   - Windows SmartScreen may say *"Windows protected your PC"*, because the app isn't code-signed. Click **More info → Run anyway**, or [build it yourself](#building-from-source).
4. Optional, but recommended: stop Logitech's tray apps from competing with X52 Control. Open **Task Manager → Startup apps** and disable **X52** and **FlightSupport**, then click **Close Logitech tray apps** on X52 Control's **Settings** page. This leaves Logitech's driver in place; it only stops their tray programs.
5. Optional: on the **Settings** page, turn on **Start with Windows**.

There's nothing to uninstall: see [Removing it](#removing-it).

## Quick start

1. Open **Curves**, pick an axis (for example *Stick Y*), and click a preset such as **Smooth** or **Precise**. Move the stick and watch the amber dot follow the curve.
2. To use a different curve in another mode, select **Mode 2** and click **Customize**. Any mode you don't customize uses Mode 1's curve.
3. Open **Display** and type into the three lines, or pick a preset. Click a token such as `{throttle}` to show live values.
4. Open **Mouse** and tune the pointer speed, fine control and scroll amount.
5. Click **Save** (top right). Your settings come back every time the app starts.

## Guide

### Curves

- **Centered** axes (stick, twist) mirror the curve around the middle. **Full range** axes (throttle, rotaries, slider) run from one end to the other. You can switch either way per axis.
- **Curvature** above 0 softens the center for fine control (classic "expo"). Below 0, small movements become more aggressive.
- **Center deadzone** ignores small movements around the middle. **Outer deadzone** reaches 100% before the physical end stop. **Output limit** caps the maximum.
- **Custom points:** drag points in the graph, double-click to add one, right-click to remove one. Curves must rise from left to right, because the driver can't invert an axis (invert it in your game instead).
- **Mode 1/2/3** follow the throttle's mode dial, and **Pinkie** edits the curves used while the pinkie switch is held. A layer you haven't customized inherits from its parent: the pinkie layer inherits from its mode, and Modes 2 and 3 inherit from Mode 1. An amber dot on a mode tab means it has its own curve.
- The mode dial and pinkie switch are used to switch layers, so games don't see them as buttons.

### Display (MFD)

Each line holds up to 16 characters and can mix text with tokens:

| Token | Shows | Token | Shows |
|---|---|---|---|
| `{throttle}` | Throttle % | `{time}` | 14:05 |
| `{bar}` | Throttle as a bar `[=====     ]` | `{time12}` | 2:05 PM |
| `{x}` `{y}` `{twist}` | Stick axes, −100 to +100 % | `{sec}` | 14:05:09 |
| `{rot1}` `{rot2}` `{slider}` | Throttle axes % | `{date}` / `{day}` | 26/11/26 / THU |
| `{mode}` `{pinkie}` | `MODE 2`, ` +P` | `{profile}` | Profile name |

Clock 1 follows your PC's time. Clocks 2 and 3 can show any time zone. Updates to the display are deliberately rate-limited (see [Why is the display update rate limited?](#troubleshooting)).

### Mouse

- **Smooth (X52 Control):** the app reads the ministick and wheel and moves the mouse itself, with eased speed, a "fine control" curve, a deadzone, smooth scrolling and adjustable scroll distance. It needs X52 Control running; the tray is enough.
- **Classic (Logitech driver):** the driver does it, the way Logitech's software did. It works without the app running, but is coarse.
- **Mouse buttons:** mouse fire = left click, wheel click = right click.

### Where things are stored

| What | Where |
|---|---|
| Profiles | `%APPDATA%\X52Control\Profiles\*.json` |
| App settings | `%APPDATA%\X52Control\settings.json` |
| Generated driver profiles | `%LOCALAPPDATA%\X52Control\driver\` |
| Start with Windows | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `X52Control` |

## Troubleshooting

<details>
<summary><b>The stick is off-center or has "lost calibration"</b></summary>

The X52 sets its own center whenever the stick restarts, using whatever position it's in at that moment. If that happens while you're holding it deflected, the new "center" is off. **Fix:** let go of the stick, unplug the X52's USB cable for a few seconds, and plug it back in. X52 Control reconnects automatically.

If X52 Control shows an **"X52 hiccup"** notification, the throttle briefly refused a USB command, which is when this can happen. Replug as above if the stick feels off.

</details>

<details>
<summary><b>Why is the display update rate limited?</b></summary>

Sending display or clock commands back to back makes the throttle drop its link to the stick, and the stick then re-centers wherever it is. X52 Control leaves at least 6 ms between USB commands and updates one display line at a time. In testing, a continuous paced flood ran for 20 s without a single re-center. See [docs/PROTOCOL.md](docs/PROTOCOL.md#hardware-behaviour).

</details>

<details>
<summary><b>My curves don't seem to apply in a game</b></summary>

- Check the sidebar: it should say **Profile loaded in driver**.
- Many games add their own curves, deadzones or saturation. Set those to linear and 0 in the game.
- Logitech's page in Windows **Game Controllers → Properties** puts the driver in a "control panel mode" that bypasses curves, and that can stick. Restart X52 Control to turn it off.

</details>

<details>
<summary><b>Logitech's software keeps replacing my profile</b></summary>

X52 Control checks every few seconds and puts your profile back, but it's cleaner to stop Logitech's tray apps (see [Install](#install), step 4).

</details>

<details>
<summary><b>The ministick or scroll wheel does nothing</b></summary>

In **Smooth** mode, X52 Control has to be running (the tray is enough). Switch to **Classic** on the Mouse page if you want it to work without the app.

</details>

<details>
<summary><b>Scrolling goes the wrong way</b></summary>

Turn on **Reverse direction** on the Mouse page. Logitech's own stock profile scrolls backwards; X52 Control uses the direction measured on real hardware.

</details>

<details>
<summary><b>An axis doesn't reach 100%</b></summary>

Check the **Live input** page while you push the axis to its end stops. If it shows 100% there but not in-game, the game is limiting it. If not, check you haven't set an output limit or outer deadzone on the Curves page. `RangeTest.exe` ([diagnostics](docs/DIAGNOSTICS.md)) measures the raw range.

</details>

## Removing it

1. Turn off **Start with Windows** on the Settings page, then exit X52 Control from the tray icon.
2. Delete the X52 Control folder, `%APPDATA%\X52Control` and `%LOCALAPPDATA%\X52Control`.
3. Unplug and replug the stick. The Logitech driver loads its stock profile again.

X52 Control never modifies Logitech's drivers, the registry outside its own Run entry, or the stick's firmware. Profiles it loads last until the stick is replugged.

## Building from source

No SDK is needed: the build uses the C# compiler that ships with Windows (.NET Framework 4.x).

```bash
powershell -ExecutionPolicy Bypass -File build.ps1
```

This produces `bin\X52Control.exe`. Other options:
- `-Diagnostics` also builds the [diagnostic tools](docs/DIAGNOSTICS.md).
- `-Package` writes a release zip to `dist\`.

`X52Control.exe --shots <folder> [--demo]` renders every page to PNG, which is how the screenshots are made.

| Path | Contents |
|---|---|
| `src/X52Driver.cs` | Driver interface: profile IOCTLs and paced USB vendor commands (MFD, clock, brightness) |
| `src/Profile.cs`, `src/Curve.cs` | Profile model, curve math and `.pr0` driver-profile generation |
| `src/HidInput.cs`, `src/MouseEngine.cs` | Input reading, smooth mouse and scroll emulation |
| `src/AppCore.cs` | Device thread: connect and reconnect, apply, MFD and clock updates |
| `src/*Page.cs`, `src/Ui.cs`, `src/Visuals.cs`, `src/CurveEditor.cs` | WinForms UI |
| `diagnostics/`, `tools/` | Hardware test tools and the raw driver probe |

## How it works

X52 Control generates a driver profile (`.pr0`) from your settings and loads it through the driver's own interface, the same one Logitech's profiler uses. Curves are expressed as point lists that the kernel driver applies to every input report. The display, clock and brightness are USB vendor commands that the driver forwards to the throttle.

The full reverse-engineered details (IOCTLs, the profile format and curve syntax, MFD commands, report layout and hardware quirks) are in **[docs/PROTOCOL.md](docs/PROTOCOL.md)**. They may be useful if you're writing your own X52 tool.

## Contributing

Issues and pull requests are welcome, especially reports from **X52 Pro** and original-X52 owners. When reporting a problem, please include:
- your stick model and the driver version (both on the **Settings** page);
- your Windows version;
- what you expected, and what happened.

Ideas on the list:
- button-to-keyboard macros (the driver supports them);
- automatic profile switching per game;
- sim telemetry on the MFD;
- X52 Pro per-button LED colors.

## Disclaimer

X52 Control is an independent project. It isn't affiliated with, endorsed by or supported by Logitech or Saitek. "Saitek", "Logitech" and "X52" are trademarks of their respective owners. It uses Logitech's installed driver through that driver's own interfaces and doesn't include or redistribute any Logitech files. Use it at your own risk.

## License

[MIT](LICENSE)
