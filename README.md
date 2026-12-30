**English** | [Português](README.pt-BR.md) | [Español](README.es.md)

<img src="docs/icone.png" alt="" width="96">

# Open Haylou

**For the Haylou S40, on Windows.** Independent project, not made or endorsed by Haylou.

The open-source alternative to **Haylou Sound** for the Haylou S40 headset. It runs natively on Windows 11 and talks to the headset over Bluetooth: no phone, no emulator, no account.

![The app showing the live spectrum, media controls and headset settings](docs/screen-en.png)

[**Download the latest version**](../../releases/latest)

## Why use it instead of Haylou Sound

| | Open Haylou | Haylou Sound |
|---|---|---|
| Runs on | Windows 11, native | Android and iOS |
| Account | None | Haylou account, or guest mode |
| Location permission | Never asked | Asked, to find the headset |
| Facebook SDK and Google Analytics | None | Both included |
| Source code | Open, GPL-3.0 | Closed |
| Custom EQ curves | No limit | Up to 8 |
| Import and export curves (Equalizer APO, AutoEq) | Yes | No |
| Compare two curves with one button, undo | Yes | No |
| Live spectrum of what is playing | Yes | No |
| Profile per program or game | Yes | No |
| Automatic transparency during calls | Yes | No |
| Keyboard shortcuts | Yes | No |
| Codec in use, and AAC or SBC choice on the PC | Yes | No |

**Where Haylou Sound is still better:** it works away from the PC, supports other Haylou models, has a library of ready-made curves (Sound Market), restores factory settings, and is the proven way to update the firmware.

<sub>Haylou Sound was checked in the Android package, version 1.5.8, in December 2026. The iOS version may differ. Exodus Privacy also lists the [trackers found in version 1.3.7](https://reports.exodus-privacy.eu.org/en/reports/520069).</sub>

## What it does

- **Equalizer:** 10 draggable bands, the headset's presets, named curves, compare, undo with Ctrl+Z, and `.txt` import and export
- **Live spectrum:** detailed, in 10 bands lined up with the equalizer, or as bars, with adjustable fall speed, frame rate and Bluetooth delay. The window color follows the sound. The curve appears when you touch the equalizer
- **Media controls:** what is playing on the PC, previous, play or pause, and next
- **Noise:** ANC with strength and wind filter, adaptive, and transparency
- **Sound:** spatial audio (dynamic or static, with Music, Running and Movie scenes), game mode, LDAC and two devices
- **Automation:** profiles that apply when a program opens and revert when it closes, and transparency while a program uses the microphone
- **Codec:** the codec in use, its real bitrate in AAC, and a choice between AAC and SBC
- **Windows:** tray icon with battery and noise modes, shortcuts, low battery warning, start with Windows, headset microphone on or off, always on top
- **Headset:** rename, find, firmware update and hidden options (experimental)
- In English, Portuguese and Spanish, with a light, dark or black (OLED) theme and the accent color you choose, or the color of the cover of the music playing

## Install

1. Download the `.zip` from [Releases](../../releases/latest) and extract the folder.
2. Connect the S40 to Windows over Bluetooth.
3. Open `S40.exe`.

The program isn't digitally signed, so Windows may show a SmartScreen warning the first time. You don't need to install .NET. Requires 64-bit (x64) Windows 11.

## What needs administrator

The app runs as a normal user. Windows shows its permission prompt only when you use one of these three functions:

| Function | Why |
|---|---|
| Measure the codec in use (**Measure** button) | Reads the PC's Bluetooth traffic while measuring |
| Switch between AAC and SBC | Changes a Windows Bluetooth driver option |
| Turn the headset microphone on or off | Turns a Windows device on or off |

Everything else works without it: equalizer, noise, spatial audio, spectrum, media, profiles, shortcuts and firmware update. If you refuse the prompt, only that function stops.

## Good to know

- The headset talks to one app at a time. If you use Haylou Sound in an Android emulator on this PC, close it first.
- Closing the window keeps the app in the tray. To exit, use **Exit** on the icon.
- **Find:** the headset beeps louder and louder until you stop it. It only works while the headset is on and connected to the PC.
- **Spatial audio:** turning it on turns LDAC off, and the headset reconnects in a few seconds.
- **LDAC:** the switch is for phones and other devices that send LDAC. On the PC it changes nothing, because the Windows audio driver doesn't send LDAC.
- **Switching the codec** changes a Windows driver option (`BluetoothAacEnable`) for every headset on the PC and restarts Bluetooth. Choosing AAC undoes it. If an open video stops with an audio error, reload the page.
- **SBC:** the app shows the S40's calculated maximum (245 kbps), because the Bluetooth chip does the encoding and doesn't report the real rate.
- **Headset microphone:** when a program uses it, Bluetooth switches to call mode and the sound gets worse. Turning it off avoids that.
- **Hidden options:** they exist in the original app's code, but we don't know how they work on the S40 yet. If you change what the headset buttons do, the app can't change it back.
- **Presets:** the headset doesn't report their curves, so the drawing is only illustrative.
- **Settings folder:** the app used to be called Haylou S40, so the program is still `S40.exe` and your settings stay in `%LOCALAPPDATA%\HaylouS40`.
- **Privacy:** the spectrum uses the PC's sound output, not the microphone, and nothing is recorded or sent. The app goes online only to check GitHub for a new version once a day (you can turn it off) and Haylou's server when you look for a firmware update.
- **Firmware update:** the file comes from Haylou's server and is only written after you confirm. It has been tested **only with a simulated headset**. If you'd rather not risk it, use Haylou Sound on your phone.

Tested with a single S40. Still untested on the real headset: saving a new name, the "Find" beep, the button function and the firmware update.

## Build

With the .NET 10 SDK:

```
dotnet publish app -c Release -o programa
```

The headset protocol is documented in [docs/protocolo.md](docs/protocolo.md) (in Portuguese).

## License

[GPL-3.0](LICENSE): you can use, study, change and share it, and modified versions you distribute must stay open under the same license. As an additional permission under section 7, you may combine and distribute it with the Microsoft .NET runtime, the Windows App SDK and Win2D.

Independent project, not affiliated with or endorsed by Haylou. Haylou and Haylou Sound are names of their respective owners.
