# Cast Desk Remote

A Bluetooth remote for a Chromecast with Google TV. The Windows app runs on a PC. The iPhone app is the same remote for iOS 27, signed with a development profile and sideloaded. It is meant for a factory unit that is not on Wi-Fi yet, and for a Chromecast whose remote is missing.

The white remote is a Bluetooth Low Energy keyboard. The Chromecast connects to it. These apps advertise in that same role and send D-pad, OK, Back, Home, volume, and media keys. The box at the bottom types a Wi-Fi password into whatever text field is open on the TV.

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

The PC's Bluetooth adapter must support the Low Energy peripheral role. The activity log says so when it does not. A different USB Bluetooth adapter is the fix in that case.

The G454V screen that says "Searching for accessories" keeps a Bluetooth report only when that one report contains both the HID service `1812` and appearance `0x0180`. The app advertises those together under the name Cast Remote. Windows may refuse a second connectable advertisement. When it does, the log says the combined packet is non-connectable, and that screen can still hide the PC. iOS 27 can advertise the HID service and the name, and it cannot put appearance `0x0180` in the advertisement, so the same screen usually leaves the iPhone off the list.

## iPhone on iOS 27

The Xcode project is in `ios/`. The bundle id is `app.huckleberry924.eggplant2517`. That is the app id on the development profile for team `8285PAZVAJ`. The profile covers one device and is valid through April 9, 2027. The signed app installs when the bundle id stays that value.

iOS 27 can advertise the HID service and the name Cast Remote. Appearance `0x0180` is outside what an app can put in the advertisement, and Google TV uses that value when it lists remotes, so the Chromecast may skip the phone. The Windows app broadcasts that flag. Leave the iPhone app in the foreground with the screen awake. iOS stops advertising when the app leaves the screen. Developer Mode has to be on under Settings, Privacy & Security.

Archive the IPA on a Mac with Xcode 26 or newer:

```bash
cd ios
./build-unsigned-ipa.sh
P12_PASSWORD='the-p12-password' ./sign-ipa.sh /path/to/cert.p12 /path/to/profile.mobileprovision build/CastDeskRemote-unsigned.ipa
```

Install `ios/build/CastDeskRemote-unsigned-signed.ipa`, or upload `ios/build/CastDeskRemote-unsigned.ipa` to KravaSigner and sign it for UDID `00008150-000E2D483E42401C`. On that page, check Match provisioning identifier so the bundle id stays `app.huckleberry924.eggplant2517`.

Pair the development `.p12` with the development profile, or the distribution `.p12` with the distribution profile. Both profiles include that iPhone. `sign-ipa.sh` keeps the debugger entitlement only when the profile is a development profile. The password is read from `P12_PASSWORD` and is not stored in this repository. Keep the `.p12` and the `.mobileprovision` on your machine.

On Linux, `sign-ipa.sh` uses [zsign](https://github.com/zhlynn/zsign) when it is installed. On a Mac it uses `codesign` and a temporary keychain.

`.github/workflows/ios-ipa.yml` builds that unsigned IPA on a GitHub-hosted Mac runner, and signs it when the repository secrets `IOS_P12_BASE64`, `IOS_PROVISION_BASE64`, and `IOS_P12_PASSWORD` are set. Those values stay in GitHub secrets. They are not files in this repository.

The HID report map and the US keymap are checked with:

```bash
cd ios
swift test
```

## Build the Windows app

The SDK is .NET 10.

```powershell
dotnet test CastDeskRemote.slnx -c Release
dotnet publish src/CastDeskRemote/CastDeskRemote.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 --self-contained true -o dist -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
```

The published program is `dist/CastDeskRemote.exe`.
