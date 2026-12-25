# OtoWake

[![PayPal](https://img.shields.io/badge/Donate-PayPal-00457C?style=for-the-badge&logo=paypal&logoColor=white)](https://paypal.me/ServalC4t)

[日本語の説明はこちら](README.ja.md)

A small Windows tray tool that copies what you hear on one or more output devices, and microphones or other inputs, to other output devices, for example your headphones and your mic to the HDMI output that feeds a capture card.

- The original output is not rerouted, so no delay is added to it. The tool only taps the sound.
- No driver or virtual device. It uses WASAPI loopback, which is built into Windows.
- The UI is in Japanese on a Japanese Windows and in English otherwise.

## Install

Get one of these from the Releases page. Both need 64-bit Windows 10 or 11.

- **Installer** (`OtoWake-x.y.z-setup.exe`): installs for the current user, adds a Start menu entry, and can be removed from Windows Settings.
- **Zip** (`OtoWake-x.y.z.zip`): extract anywhere and run `OtoWake.exe`.

The files are not code-signed, so Windows may warn on first run.

## Build

The C# compiler that ships with Windows is enough. Nothing is downloaded.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

## Use

1. Put `OtoWake.exe` somewhere permanent and run it.
2. Choose what to copy from and where to copy it to, then press OK.
3. Right-click the tray icon for the menu.

| Menu | What it does |
|---|---|
| Settings... | Choose sources and targets (multiple allowed). Double-clicking the icon opens it too |
| Start with Windows | Runs at sign-in (off by default) |
| Exit | Closes the tool |

If you move the exe after turning on "Start with Windows", turn it on again. To remove the tool, turn that option off, exit, and delete the exe and `%APPDATA%\OtoWake`.

"Default output device" as a source follows the Windows default when you switch it. Several sources are mixed on each target. A device cannot be both a source and a target, because the sound would loop. Microphones and other input devices can be sources too (shown with `[Input]`). If you were using "Listen to this device" in Windows for that microphone, turn it off, or the voice is heard twice. If nothing comes through, check that Windows allows desktop apps to use the microphone. Copying a microphone to speakers it can hear causes feedback.

## Limitations

- Sound from apps that use exclusive mode cannot be copied.
- The copy lags by some tens of milliseconds. If it is out of sync with video, adjust the sync offset on the receiving side.
- Two devices run on separate clocks, so rare small dropouts are possible over long sessions (see `droppedPackets` and `refills` in `otowake.log`).
- The volume of the copy follows the volume setting of the target device.

## Support

If you find OtoWake useful, please consider supporting the development!

[![PayPal](https://img.shields.io/badge/Donate-PayPal-00457C?style=for-the-badge&logo=paypal&logoColor=white)](https://paypal.me/ServalC4t)

## Files (in `%APPDATA%\OtoWake`)

- `otowake.settings.txt`: your sources and targets. Delete it to be asked again.
- `otowake.log`: activity log.
