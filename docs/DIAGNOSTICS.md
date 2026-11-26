# Diagnostic tools

Small console programs for checking an X52 and for reverse-engineering work. Build them with:

```bash
powershell -ExecutionPolicy Bypass -File build.ps1 -Diagnostics
```

They land in `bin\` next to `X52Control.exe`. Close X52 Control before running the ones that send commands to the stick, so the two don't compete.

| Tool | What it does | When to use it |
|---|---|---|
| `RangeTest.exe [seconds]` | Records the lowest and highest value each axis reaches while you sweep everything for 40 s (or the given time). | An axis seems "short" or doesn't reach full travel. |
| `CenterTest.exe` | Reports where X, Y and twist rest while untouched (you move only the throttle, so the stick sends reports), then their full range. | The stick seems off-center. A good stick rests at 1024 / 1024 / 512 with no jitter. |
| `WheelTest.exe` | Logs every throttle-wheel click while you scroll one way, then the other, and reports any that go the wrong direction. | Scrolling feels reversed or erratic. |
| `StressTest.exe` | Three 20 s phases while you hold the stick fully right: baseline, heavy display traffic, and you wiggling the stick-to-throttle cable. Detects the stick re-centering on its own. | Calibration drifts during use. Points to the cable or to USB traffic. |
| `IsolateTest.exe [firstStep] [seconds]` | Holds-right test that steps through each command type (clock, date, SHIFT, brightness, MFD lines at different rates, back-to-back bursts) and reports the first one that makes the stick re-center. Appends results to `isolate-results.txt`. | Finding which USB traffic upsets a particular stick. |
| `MouseTest.exe` | Moves the cursor 40 px and back with `SendInput`, and prints the ministick speed curve. | Checking that mouse injection works on a machine. |
| `SelfTest.exe [status\|pr0\|apply\|clear]` | Prints driver status and axis readings. `pr0` prints a generated driver profile, `apply` loads a test curve (cubic throttle) and reads the axes back, `clear` restores Logitech's default profile. | Checking that the driver interface works. |
| `X52Probe.exe <command>` | Raw driver access: `enum`, `info`, `getprofile`, `setprofile <file>`, `clear`, `hid [count]`, `mfd <line> <text>`, `vout <req> <value> <index>`, `vin <req> <value> <index> <len>`, `cpltest` (turns control panel mode on and leaves it on) / `cploff`. | Reverse-engineering. See [PROTOCOL.md](PROTOCOL.md). |

> **Heads-up**
> - `StressTest` and `IsolateTest` are designed to provoke a re-center. Afterwards the stick may rest off-center; let go of it and unplug/replug the X52.
> - `X52Probe vout` sends arbitrary vendor commands. Some vendor commands on Saitek devices write to on-board memory, so only send ones listed in [PROTOCOL.md](PROTOCOL.md).
> - Control panel mode bypasses all curves and survives the process that turned it on. If you turn it on with `X52Probe`, turn it off again with `X52Probe cploff`, or restart X52 Control.
