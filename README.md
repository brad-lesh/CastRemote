# Cast Desk Remote

A Windows app that turns a PC into the Bluetooth remote for a Chromecast with Google TV. It is meant for a factory unit that is not on Wi-Fi yet, and for a Chromecast whose remote is missing.

The white remote is a Bluetooth Low Energy keyboard. The Chromecast connects to it. This app advertises the PC in that same role and sends D-pad, OK, Back, Home, volume, and media keys. The box at the bottom types a Wi-Fi password into whatever text field is open on the TV.

## Run it

Use the file `dist/CastDeskRemote.exe` on Windows 10 version 21H2 or Windows 11. No installer and no .NET setup are required. Copy the exe anywhere and open it.

Windows SmartScreen may say the publisher is unknown, because the exe is not code-signed. Choose More info, then Run anyway.

Leave the app open while you use it. Closing it stops the Bluetooth remote.

## Pair a factory Chromecast

1. Plug in the Chromecast and select its HDMI input. Wait until the TV is looking for a remote.
2. In this app, click **Start remote**. If Windows asks to allow a Bluetooth pairing, accept it.
3. When the status says the Chromecast is connected, use the pad. With this window in front, the arrow keys, Enter, Esc, and Backspace do the same thing.
4. For Wi-Fi, highlight the password field on the TV and press OK. Type the password in the box at the bottom, then **Send to Chromecast**. Characters are a US keyboard. If the Chromecast layout is not English (US), symbols can differ.
5. If the Chromecast never connects, close the app, open it again, turn off **Require encrypted pairing**, click **Start remote**, and power-cycle the Chromecast.

The small button on the Chromecast, beside the HDMI plug, opens pairing again if setup has moved past that screen. On a device that is already set up, use Settings, Remotes and accessories, Pair remote or accessory, and choose this PC's Bluetooth name.

## What this remote does not do

The original remote talks to the Chromecast over Bluetooth and to the television over infrared. This app is the Bluetooth half. Television power and volume that the white remote sends by infrared stay on the TV's own remote. Volume in this app is the Chromecast's own volume, which many TVs follow over HDMI-CEC. Voice search is not included.

The PC's Bluetooth adapter must support the Low Energy peripheral role. The activity log says so when it does not. A different USB Bluetooth adapter is the fix in that case. Google TV also ignores peripherals that do not advertise a remote or keyboard appearance. The app broadcasts appearance `0x0180` (generic remote control). If Windows drops that broadcast, the log says the appearance broadcast did not start.

## Build

The SDK is .NET 10.

```powershell
dotnet test CastDeskRemote.slnx -c Release
dotnet publish src/CastDeskRemote/CastDeskRemote.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 --self-contained true -o dist -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
```

The published program is `dist/CastDeskRemote.exe`.
