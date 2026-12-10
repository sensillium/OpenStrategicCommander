# Strategic Commander for Windows 11 x64

A new 64-bit app for the Microsoft SideWinder Strategic Commander. It uses the HID driver built into Windows, so no driver is installed. The 2015 code in the repository root is not used by it.

## Build and run

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet build src/StratComm.slnx -c Release
dotnet run --project src/StratComm.Tests -c Release
src\StratComm.App\bin\Release\net10.0-windows\StratComm.exe [profile.json]
```

## Use

- Buttons 1-6, +, - and Record can each have a different key for every switch position and combination of Shift buttons.
- Click a button in the window, then press the key you want. Changes are saved straight away.
- A key stays down for as long as the device button does.
- Lit buttons have a key on the current layer.
- Profiles are kept in `%APPDATA%\OpenStrategicCommander` unless you save them elsewhere.
- If a game runs as administrator, run this app as administrator too. Windows blocks key input from a normal app to an elevated one.

### Controller output

"Act as an Xbox controller" makes Windows and games see a virtual Xbox 360 controller. It needs the ViGEmBus driver, which other software such as Sunshine installs.

| Device | Controller |
| --- | --- |
| Tilt | Left stick |
| Twist | Right stick, left and right |
| 1, 2, 3, 4 | A, B, X, Y |
| 5, 6 | Left and right bumper |
| +, - | Start, Back |
| Shift 1, Shift 2, Shift 3 | Left trigger, right trigger, left stick click |
| Record | Right stick click |

A button that has a key on the current layer sends the key instead. Turn off "Send keys" to send every button to the controller and no keys at all.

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
