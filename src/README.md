# Strategic Commander for Linux and Windows 11

A new 64-bit app for the Microsoft SideWinder Strategic Commander. It uses the HID driver built into Linux and Windows, so no driver is installed. The 2015 code in the repository root is not used by it.

| Project | Purpose |
| --- | --- |
| `StratComm.Core` | Device, profiles, key and controller output for both systems |
| `StratComm.Linux` | The Linux app, using [Avalonia](https://avaloniaui.net) |
| `StratComm.App` | The Windows app, using WPF |
| `StratComm.Tests` | Tests. Run them with `dotnet run --project src/StratComm.Tests` |

## Install on Linux

Works on 64-bit distributions with systemd, under Wayland or X11. On Arch and CachyOS:

```
sudo pacman -S --needed dotnet-sdk
./packaging/linux/install.sh
```

The script lists the package to install on other distributions. It builds the app, installs it in your home folder, and adds it to the applications menu. It asks for your password once, to install these two files:

- `/etc/udev/rules.d/60-strategic-commander.rules` lets the person at the computer open the device and `/dev/uinput`.
- `/etc/modules-load.d/strategic-commander.conf` loads the kernel's `uinput` module at start-up. The app uses it for its virtual keyboard and controller.

Access to `/dev/uinput` lets any program you run create a virtual keyboard. Steam's own device rules commonly allow the same thing.

Run the script again to update, or with `--uninstall` to remove the app. Profiles are kept.

### Differences on Linux

- Profiles are kept in `~/.config/OpenStrategicCommander/Profiles`. Profiles made on Windows work if you copy them there, but choose the game again, because its path is different.
- Windows games under Proton or Wine are recognised by their own .exe file.
- Loading a profile when its game is in front works for windows that use X11, including through XWayland. Proton games do unless you set `PROTON_ENABLE_WAYLAND=1`. It does not work for programs that use Wayland directly, or inside a gamescope session.
- Your desktop may keep some keys for itself, such as those with the Super key, so they cannot be chosen in the window.
- On a desktop without a system tray, such as plain GNOME, start the app again to open its window.

## Build and run on Windows

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet build src/StratComm.App -c Release
dotnet run --project src/StratComm.Tests -c Release
src\StratComm.App\bin\Release\net10.0-windows\StratComm.exe [profile.json] [--tray]
```

## Use

This describes the Windows app. The Linux app works the same way, with the system tray in place of the notification area and "Start at login" in place of "Start with Windows".

- Each game can have its own profile. Pick one at the top, or make one with New or Copy. Changes are saved as you make them.
- Choose the game a profile is for, and the profile loads whenever that game comes to the front. It stays loaded when you leave the game.
- Closing the window leaves the app running in the notification area. Click its icon to open it, or right-click and choose Exit.
- "Start with Windows" is on to begin with and starts the app in the notification area when you sign in. Turn it off in the window.
- The four groups are the keys used with no Shift button and with Shift 1, 2 or 3 held. The switch on the device selects one of three sets of those groups. The group in use is outlined.
- Click a button in the window, then press the key you want. Right-click it to give the key a name or clear it.
- A key stays down for as long as the device button does. Nothing is repeated or sequenced: one press is one key combination.
- Lit buttons on the device have a key in the group in use.
- Tilt and twist can each move a controller stick, press keys, or do nothing. Tilt presses two keys at once on the diagonals.
- The dead zone is how far you can move before anything happens.
- Profiles are kept in `%APPDATA%\OpenStrategicCommander\Profiles`.
- If a game runs as administrator, run this app as administrator too. Windows blocks key input from a normal app to an elevated one.

### Controller output

"Act as an Xbox controller" makes games see a virtual Xbox 360 controller. On Linux this is built in. On Windows it needs the ViGEmBus driver, which other software such as Sunshine installs.

| Device | Controller |
| --- | --- |
| Tilt, when set to Left stick | Left stick |
| Twist, when set to Right stick | Right stick, left and right |
| 1, 2, 3, 4 | A, B, X, Y |
| 5, 6 | Left and right bumper |
| +, - | Start, Back |
| Shift 1, Shift 2, Shift 3 | Left trigger, right trigger, left stick click |
| Record | Right stick click |

A button that has a key on the current layer sends the key instead. Turn off "Send keys" to send every button to the controller and no keys at all, including keys set for tilt and twist.

## Device protocol

USB ID 045E:0033. Input report 1 is 7 bytes:

| Bits | Meaning |
| --- | --- |
| byte 1, byte 2 bits 0-1 | X, signed 10-bit |
| byte 2 bits 2-7, byte 3 bits 0-3 | Y, signed 10-bit |
| byte 3 bits 4-7, byte 4 bits 0-5 | Twist, signed 10-bit |
| byte 5 | Buttons 1-6, +, - |
| byte 6 bits 0-3 | Shift 1-3, Record |
| byte 6 bits 4-5 | Switch: 3 is position 1, 2 is position 2, 1 is position 3 |

Feature report 1 sets the lights: two bits each for buttons 1-6 and Record, the first for on and the second for blink. Feature report 2 is the blink on and off time.

The layout was checked against a real device. The axis layout and the meaning of feature report 2 come from [libstratcom](https://github.com/ComicSansMS/libstratcom) (MIT).
