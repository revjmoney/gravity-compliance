<h1 align="center">Gravity Compliance</h1>

<p align="center"><b>Your monitor was installed in the wrong hemisphere. We are here to help you certify it.</b><br>
Program No. 3 from the <a href="https://github.com/revjmoney/office-of-useless-software">Office of Useless Software</a>.</p>

<p align="center">
  <a href="https://buymeacoffee.com/revjmoney"><img src="docs/img/buy-me-a-coffee.svg" width="300" alt="Buy me a coffee"></a>
</p>

<p align="center">By Rev. J. Money Â· <a href="https://jmscnc.com">jmscnc.com</a></p>

## Notice of hemispheric reassignment

An audit has found that your monitor faces the Southern Hemisphere. Gravity will be adjusted to comply. You will be asked to complete **Form 180-G, Certification of Hemispheric Orientation**. Doris at the front desk will review it. She will reject it at least once.

| Service | Detail |
|---|---|
| Gravity adjustment | At random, your desktop turns upside down and your open windows fall to the new floor, which is the top of your screen. |
| Form 180-G | Certify your latitude (south only), which way is down, what has fallen off your desk since 9:00 AM, and the direction your sink drains. Sign with the mouse provided. The mouse provided is upside down. |
| Review | Doris rejects the form for a reason, returns it to you, and eventually approves it. Your monitor is placed on probation. |
| Analog weather | Snow, a rolling bar, vertical hold slipping, color bleed, and an old tube switching off. One to three seconds. You may keep working. |
| Digital turbulence | Blocks shifting sideways, red and blue pulling apart, tearing, and a frozen frame smearing like a broken video. One to three seconds. |
| Budget measures | Your desktop is reduced to 16 colors to meet the 1987 budget, or 256 colors to meet the 1993 budget, for about a minute. Everything still works. It just looks like 1987. |
| Severity | Mild, Standard or Hostile, in the tray menu. Hostile flips about once an hour. |
| Incidents | Any incident on request from the tray menu, for demonstrating to colleagues. Also **Run the full demo**, or start it with `GravityCompliance.exe /demo`. `/flip` flips once. |

## Install

64-bit Windows 10 (version 2004 or later) or Windows 11, with .NET Framework 4.5 or later, which they include. Nothing to download. Build it with the compiler Windows already has:

```powershell
powershell -ExecutionPolicy Bypass -File .\Build.ps1
```

Then run `GravityCompliance.exe`. It waits in the tray. Nothing happens for the first ten minutes.

## What it really does to your PC

*This section is not a joke.*

- **Exit:** **Esc** ends whatever is on screen at once. **Ctrl+Alt+Q** removes everything and quits, and so does **Leave the hemisphere** in the tray menu. Ctrl+Alt+Q is shared with the other programs from the Office of Useless Software: one press closes all of them. If a different program has taken the shortcut, Gravity Compliance refuses to start.
- **Nothing on your PC is turned, changed or set.** The upside-down desktop is a picture in a window on top of your screen. The display, its settings, colors and the mouse pointer are never changed. If the program stops for any reason, its windows disappear and your screen is exactly as it was. During the form, the real pointer is only hidden while it is over the program's own windows, and an upside-down copy is drawn instead.
- **It takes screenshots.** Each incident starts with a screenshot of every monitor, and glitches and budget measures take several a second (about 7 on a 1080p screen) so your desktop stays live under the effect. **Screenshots are kept in memory only. They are never saved to disk, never sent anywhere, and are thrown away when the incident ends.** The program's own windows ask Windows to leave them out of screenshots, so it never photographs itself.
- **It reads where your windows are,** so they can fall. Only positions and sizes, never titles or contents.
- **Esc is borrowed** while an effect is on screen, so Esc reaches this program instead of the one you are using. It is given back when the effect ends. There is no keyboard or mouse hook.
- **Clicks:** glitches and budget measures let every click and key through to your programs. Only the flip blocks the mouse, for up to five minutes, after which gravity is restored automatically.
- **Timing:** nothing happens while a full-screen game or video is in front, while you are away from the PC, or in the first ten minutes.
- **Quiet hours:** honors the [Department of Quiet Hours](https://github.com/revjmoney/office-of-useless-software/blob/main/docs/quiet-protocol.md) (Office No. 7). While it says Gravity is quiet, and for two minutes after, no incident starts on its own; they are pushed back, not saved up. Incidents you pick from the tray still happen. Without Quiet Hours nothing changes.
- **No network, no telemetry, no autostart, no installer, no admin rights.**
- **Saved data:** `%LOCALAPPDATA%\GravityCompliance\settings.txt` holds the severity, mute, the incident number and your probation count. Nothing else is written.
- **Removal:** run `GravityCompliance.exe /forget` to delete that folder, then delete the program.

## Status

**Pre-release.** The automated tests pass with a simulated pair of monitors (one at 125%), fake screenshots and windows placed off-screen. It has not been validated on a real desktop yet.

```powershell
powershell -ExecutionPolicy Bypass -File .\Test.ps1
```

## Support

Gravity is not free. Coffee is.

<p align="center">
  <a href="https://buymeacoffee.com/revjmoney"><img src="docs/img/buy-me-a-coffee.svg" width="300" alt="Buy me a coffee"></a>
</p>

For products that do something, visit **[jmscnc.com](https://jmscnc.com)**.

## License

[GPL-3.0](LICENSE). Copyright Â© 2026 Rev. J. Money, [jmscnc.com](https://jmscnc.com).
