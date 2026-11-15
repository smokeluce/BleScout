<p align="center">
  <img src="docs/BleScout_icon_512.png" width="128" alt="BleScout icon">
</p>

<h1 align="center">BleScout</h1>
<p align="center"><b>Find the unnamed.</b></p>

<p align="center">
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-yellow.svg" alt="MIT License"></a>
  <img src="https://img.shields.io/badge/Android-8.0%2B-3DDC84?logo=android&amp;logoColor=white" alt="Android 8.0+">
  <img src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&amp;logoColor=white" alt=".NET 10">
  <a href="https://github.com/smokeluce/BleScout/releases/latest"><img src="https://img.shields.io/github/v/release/smokeluce/BleScout" alt="Latest release"></a>
  <img src="https://img.shields.io/github/last-commit/smokeluce/BleScout" alt="Last commit">
</p>

BleScout is an Android app that scans for nearby Bluetooth Low Energy devices, groups them by type even when their addresses rotate, and gives you a rough read on how close each one is. Plenty of trackers and accessories broadcast without a name, so those are what it's built to surface.

Everything stays on your phone. There's no account, no network access, and no telemetry.

<p align="center">
  <img src="docs/screenshot-1.png" width="280" alt="BleScout screenshot">
</p>

## Download

Grab the latest APK from the [Releases page](https://github.com/smokeluce/BleScout/releases/latest) and open it on your phone. Android will ask you to allow installs from your browser or file manager, since it is not from the Play Store. Needs Android 8.0 or newer.

## What it does

- Scans continuously and logs every device it hears to a local SQLite database
- **Type fingerprint** built from company ID, the start of the manufacturer data, and service UUIDs, so a device that rotates its random address still lands in the same group
- **"Unnamed only" filter**, on by default, to cut the noise
- **Distance estimate** from signal strength, smoothed over the last few readings
- **Track screen**: tap a device for a big distance readout, a getting-closer / moving-away trend, and a live signal graph
- Sort by signal, times seen, most recent, or name
- Export to CSV
- Dark theme, and a built-in Guide explaining all of it

## How the distance works

It uses a log-distance path-loss model on a median of the last 8 RSSI readings. That's good for hot/cold and not for measuring. Bodies, walls, pockets, and phone orientation can swing it by a factor of two or more. The Environment button on the track screen changes the path-loss factor (open air 2.0, indoors 2.8, cluttered 3.5) so you can tune it to where you are.

## Build and run

You need the .NET 10 SDK, the Android workload, a JDK 17, and the Android SDK. BLE scanning doesn't work in an emulator, so use a real phone with USB debugging on (Android 8.0 or newer).

```
dotnet workload install android
dotnet build src/BleScout.Android/BleScout.Android.csproj -t:InstallAndroidDependencies -f net10.0-android -p:AndroidSdkDirectory="$HOME/Library/Android/sdk" -p:AcceptAndroidSDKLicenses=True
dotnet build src/BleScout.Android/BleScout.Android.csproj -t:Run -p:AndroidSdkDirectory="$HOME/Library/Android/sdk"
```

Adjust the SDK path for your machine. If a change doesn't show up on the phone, delete the `bin` and `obj` folders under `src/` and build again.

## Project layout

- `src/BleScout.Core`: platform-neutral logic (device tracking, fingerprinting, ranging, SQLite storage) behind an `IScanner` interface
- `src/BleScout.Android`: the Android scanner and UI

Keeping the scanner behind an interface is what makes other platforms possible later.

## Known issues

- The build prints an NU1903 warning for the SQLite package bundled with `Microsoft.Data.Sqlite`. There's no patched SQLitePCLRaw yet, and the app only runs fixed local SQL. I'll drop the suppression when a fixed package ships.
- Most phones and accessories use rotating random addresses, so one physical device can show up as several rows. Use the fingerprint to spot them.
- Android pauses unfiltered scans when the screen turns off, so keep the app open while scanning.

## Ideas

- A Windows scanner reusing `BleScout.Core`
- Grouping rows by fingerprint
- GPS-tagged samples for a rough map mode

## Use it responsibly

BleScout is for finding your own gear and seeing what's around you. Don't use it to track other people.

## Contributing

Bug reports, questions, and ideas are welcome. Open an issue.

## License

MIT. See [LICENSE](LICENSE).

&copy; 2026 Paul Swonger
