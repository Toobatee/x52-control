# X52 driver and USB protocol notes

How X52 Control talks to the Saitek / Logitech X52 H.O.T.A.S. on Windows. Everything here was worked out by reading Logitech's (unobfuscated) .NET software and by testing on a real stick. Use it to build your own tools.

Test unit: X52 H.O.T.A.S., `VID_06A3 PID_075C` rev 0110, Logitech driver 8.0.116.0, Windows 11. The older X52 (`PID_0255`) and the X52 Pro (`PID_0762`) use the same driver family, but haven't been tested.

- [The Logitech driver stack](#the-logitech-driver-stack)
- [Driver interface and IOCTLs](#driver-interface-and-ioctls)
- [Profile (.pr0) format and curves](#profile-pr0-format-and-curves)
- [USB vendor commands: MFD, clock, brightness](#usb-vendor-commands-mfd-clock-brightness)
- [Input reports](#input-reports)
- [Hardware behaviour](#hardware-behaviour)
- [Verification status](#verification-status)

## The Logitech driver stack

| Piece | What it is |
|---|---|
| `SaiU075C.sys` | KMDF **lower filter** on the USB device. It forwards USB control transfers for the HID driver above it. |
| `SaiK075C.sys` (internally "SaiHid.sys", *Logitech ST Programmable Driver*) | KMDF **upper filter** on the HID joystick collection. It holds a full profile engine (shift layers, axis envelopes and curves, keyboard and mouse macros) and modules for the MFD, clock, LEDs and a raw vendor-command channel. Its device interfaces can be opened by **any user** (SDDL grants `BU`), so no admin rights are needed. |
| `SaiC075C.dll` | The joy.cpl control-panel pages (test, deadzones, MFD/LED brightness, clock). |
| `C:\Program Files\Logitech\X52\*` | .NET apps: `ST.exe` (profile editor), `X52_Profiler.exe` (tray app) and `Sd.*.dll`. They're unobfuscated, so their IL shows the exact IOCTLs. |
| `C:\Windows\System32\SaiD075C.pr0` | The driver's default profile. The driver loads it when the device starts, from `HKLM\SYSTEM\CurrentControlSet\Control\Class\{745a17a0-74d3-11d0-b6fe-00a0c90f57da}\<n>\Programming\DefaultProfile`. |

The interesting point: the kernel driver already does curves, deadzones, shift layers and MFD output. Logitech's user-mode software just doesn't expose most of it. Keep the driver and replace everything above it.

## Driver interface and IOCTLs

Open the device interface **`{0C244C6F-2C78-4F0C-A036-8DB0E9012B27}`** on the X52's HID devnode (enumerate it with `SetupDiGetClassDevs` and filter on `vid_06a3&pid_075c`). Every IOCTL is `CTL_CODE(FILE_DEVICE_UNKNOWN = 0x22, fn, METHOD_BUFFERED, FILE_ANY_ACCESS)`.

| fn | IOCTL | Purpose | Buffers |
|---|---|---|---|
| 0xA00 | 0x222800 | SetProfile | in: `00 00 00 01 FF FF FF FF 00 00` + **UTF-16LE full file path** + `00 00`; out: 4-byte id |
| 0xA03 | 0x22280C | Activate | in: `00 00 00 01` + the id from SetProfile; out: 4 bytes |
| 0xA02 | 0x222808 | Clear (revert to DefaultProfile) | in: `00 00 00 01 FF FF FF FF` |
| 0xA01 | 0x222804 | Get active profile path | in: `00 00 00 01` + IsProfileActive result; out: 6-byte header + UTF-16 path |
| 0xA0A | 0x222828 | IsProfileActive | out: 4 bytes, `FFFFFFFF` = custom profile loaded |
| 0xA08 | 0x222820 | Driver version | out: 4 × uint32 |
| 0xA12 | 0x222848 | Current shift state | out: the active shift's GUID from the profile (gives the mode and pinkie state). Reads as all zeros right after a profile load until the next input report. |
| 0xA06 / 0xA07 | 0x222818 / 0x22281C | Alias / base alias | out: 16-byte GUIDs |
| 0xA0B / 0xA0C | 0x22282C / 0x222830 | Start / stop "control panel mode" | Bypasses the profile engine (raw axes). **It stays on after your process exits**, so always stop it. |
| 0xAF3 | 0x222BCC | Vendor OUT | in: `bRequest, wValue (LE16), wIndex (LE16)`, sent as a USB control transfer (bmRequestType 0x40) |
| 0xAF2 | 0x222BC8 | Vendor IN | same input. The X52 non-Pro firmware just returns `00 22`. |

**SetProfile takes a file path, not the profile text.** The kernel driver opens and parses the `.pr0` file itself, so the file must be readable by SYSTEM; anything under the user profile works. If you rewrite a file the driver may still be reading, use alternating file names.

## Profile (.pr0) format and curves

UTF-16LE text with a byte-order mark, in a bracket syntax: `[node=value attr=value [child …]]`. Strings with spaces are single-quoted. `SaiD075C.pr0` is a complete example.

The profile editor's schema (embedded in `Sd.Common.dll` as `schema_sd.pr0`) doesn't include curves. The driver's parser does. I found this syntax by experiment, reading the axes back after each change:

```
[shift=cd957a00-26bf-4577-89ff-676166fe3b28 name='Mode 1'
  [selectionset [buttoncombo [buttonhid=0x00090018]]]
  [assignments
    [axis=0x00010030 name='X Axis' envelope=points
      [points
        [point input=0x00000000 output=0x00000000]
        [point input=0x00008000 output=0x00008000]
        [point input=0x0000FFFF output=0x0000FFFF]]]]]
```

- **`envelope=points`** plus a `[points …]` child gives a piecewise-linear curve. The domain is 0…0xFFFF, mapped onto the axis' HID logical range. 33- and 65-point curves work, and matched a computed cubic exactly (raw 214 → 167 on an 8-bit axis).
- **Flat segments work**, which is how deadzones are done. **Decreasing segments saturate to the maximum**, so the driver can't invert an axis.
- **`envelope=envelope`** plus `[envelope lran cran hran lsat ldead hdead hsat lcurve lcurvetype hcurve hcurvetype invert]` is the built-in curve (`straight` / `quadratic` / `cubic`). Any attribute you leave out defaults to 0, which saturates the output. `invert=true` saturates too. Points are strictly more flexible.
- An `[envelope …]` child without `envelope=envelope` on the axis is ignored.
- **Shift layers fall back:** a `[shift … fallback=<guid>]` inherits its parent's assignments unless it overrides them. The stock profile has Mode 1/2/3 (mode dial buttons `0x18`–`0x1A`) and pinkie variants (`+ 0x06`). Buttons used in selection sets are consumed by the driver and don't reach games.
- Axis usages (page 1): X `0x30`, Y `0x31`, Throttle `0x32`, Rotary 1 `0x33`, Rotary 2 `0x34`, Twist `0x35`, Slider `0x36`. The ministick is page 5, `0x24` / `0x26`.
- **Mouse:** `role=mouse-x` / `mouse-y` with `[mouse-x=<speed>]` turns the ministick into a mouse. `role=bands` with `[band=0x00000001 command=<guid>]` plus an `[actioncommand … [actionblock [action device=mouse usage=… page=… value=…]]]` maps buttons to mouse buttons or the wheel. Keyboard macros use the same mechanism (`device=keyboard`).

## USB vendor commands: MFD, clock, brightness

All are Vendor OUT with `bRequest = 0x91` (through IOCTL 0x222BCC above).

| wIndex | wValue | Effect |
|---|---|---|
| `0xD1` / `0xD2` / `0xD4` | `char2 << 8 \| char1` | Append 2 characters to MFD line 1 / 2 / 3 |
| `line \| 0x08` (`0xD9` / `0xDA` / `0xDC`) | 0 | Clear the line |
| `0xB1` | 0–128 | MFD backlight |
| `0xB2` | 0–128 | Button LED brightness |
| `0xC0` | `24h << 15 \| hour << 8 \| minute` | Clock 1 |
| `0xC1` / `0xC2` | `24h << 15 \| negative << 10 \| minutes` | Clock 2 / 3, as an offset from clock 1 |
| `0xC4` / `0xC8` | `field2 << 8 \| field1` / `field3` | Date (three 2-digit fields) |
| `0xFD` | `0x51` on / `0x50` off | "SHIFT" indicator |
| `0xB4` | `0x51` / `0x50` | Blink |

The MFD character set matches ASCII for printable characters. These encodings match the community [libx52](https://github.com/nirenjan/libx52) project.

> **Pace these commands.** Back-to-back vendor commands make the throttle drop its link to the stick, and the stick then restarts and re-centers on wherever it is (see below). Leave **at least 6 ms between commands** and avoid sending all three MFD lines at once.

## Input reports

The HID joystick collection sends 15-byte reports. Read them with `ReadFile` and `HidP_GetUsageValue` / `HidP_GetUsages`. Values are reported *after* the driver applied the profile, unless control panel mode is on.

| Control | Usage | Range |
|---|---|---|
| Stick X / Y | 1:0x30 / 1:0x31 | 0–2047 (rest 1024) |
| Twist | 1:0x35 | 0–1023 (rest 512) |
| Throttle, Rotary 1, Rotary 2, Slider | 1:0x32, 0x33, 0x34, 0x36 | 0–255 |
| POV 1 (stick hat) | 1:0x39 | 1–8, null when centered |
| Ministick X / Y | 5:0x24 / 5:0x26 | 0–15 (rest 7 or 8) |
| Buttons | page 9 | 1–34 (wheel: 33 = rolled away, 34 = rolled towards you) |

Reports only arrive when something changes, so an untouched stick sends nothing.

## Hardware behaviour

- **The stick sets its own center whenever it (re)starts.** Correctly centered, it rests at exactly 1024 / 1024 / 512 with a small deadzone and no jitter. If it restarts while deflected, that position becomes the new center. I measured +19% / −19% / +26% offsets at rest, and −61% after a deliberate test. Full travel is still reachable, so nothing is damaged. **Fix:** let go, then unplug and replug the X52.
- **Dense USB traffic makes the stick restart.** Back-to-back vendor commands (display, clock) starve the throttle's link to the stick. Unpaced, a flood re-centered a held stick within 0.4 s, and the device rejected some commands with `ERROR_GEN_FAILURE`. Individual commands at 300 ms intervals, and MFD updates up to five a second, never triggered it. With 6 ms between commands, a continuous flood ran 20 s without a re-center or a rejected command.
- **Scroll wheel:** rolling away from you presses button 33, towards you button 34. That's the reverse of the names in Logitech's stock profile, so the stock profile scrolls backwards.
- **Control panel mode** (IOCTL 0xA0B), as used by Logitech's control-panel test page, survives the process that set it. A crashed tool can leave curves disabled until something sends 0xA0C.

## Verification status

| Area | Status |
|---|---|
| Profile upload, activate and clear; curve points; deadzones; shift readback; driver version | Verified on hardware |
| Re-applying the profile after another program replaces it | Verified (restored within 3 s) |
| Reconnect after unplug/replug | Verified |
| MFD text, MFD and LED brightness | Verified |
| Smooth ministick mouse and scroll wheel (SendInput) | Verified |
| USB command pacing preventing re-centers | Verified (20 s flood test) |
| Per-mode and pinkie-layer curves | The driver's fallback chain works for the stock mouse assignments; per-mode curves not yet confirmed by moving the dial |
| Clock, time zones, date, SHIFT indicator | Implemented, not yet confirmed visually |
| X52 Pro (`PID_0762`), original X52 (`PID_0255`) | Detected, untested |
