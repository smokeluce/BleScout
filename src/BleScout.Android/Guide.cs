namespace BleScout.Android;

internal static class Guide
{
    public const string Text = """
This app can scan for nearby Bluetooth Low Energy (BLE) devices, log everything it hears to a local database, group devices by type even when their addresses change, estimate how close each one is, and let you walk up to a specific device using a live signal readout. Results can be exported to CSV.

GETTING STARTED
Tap Start. The first time, Android asks for Nearby devices and Location permission. Android requires location access for Bluetooth scanning; this app does not record where you are. Tap Stop to end the scan. Keep the app open and the screen on: Android pauses unfiltered scans when the screen turns off.

READING THE LIST
Each row is one device address:
- Bars and ~distance: signal strength and a rough distance guess (see Limits below).
- Address and label: the address, plus very close / near / mid / far.
- Name: the broadcast name, or <no name>.
- co: the company ID from the manufacturer data, in hex (004C is Apple, 0006 is Microsoft, 0075 is Samsung).
- fp: the type fingerprint. It is built from company ID, the start of the manufacturer data, and the service UUIDs, not from the address. Devices that rotate their address keep the same fp, so rows with the same fp are probably the same kind of device, and often the same one.
- dBm (max): smoothed signal now, and the strongest signal ever heard from it.
- Hint: a guess from the address bits (RandomStatic, ResolvablePrivate, or PublicOrNonResolvable). Android does not expose the real address type.
- x and Ns ago: how many times it was heard, and how long since the last packet.

UNNAMED ONLY
On by default. Many trackers and accessories broadcast no name, so hiding named devices cuts clutter. Turn it off to see everything. It also applies to Export CSV.

SORTING
Tap Signal, Seen, Recent, or Name. Tap the active one again to flip the direction. Signal puts the strongest devices first, which is usually the ones nearest to you.

FINDING A DEVICE
Tap a row to open the track screen. It shows a large distance estimate, a trend (getting closer, moving away, steady), the live signal graph, and the device details. To home in on something:
1. Stand still for a few seconds so the estimate settles.
2. Walk slowly and watch the trend. Getting closer means the signal is rising.
3. Turn your body. People block Bluetooth, so the signal is often strongest when you face the device.
4. When the max signal stops improving as you move, you are about as close as the signal can tell you. Look around by hand from there.
The Environment button on the track screen changes how aggressively distance is calculated: open air 2.0, indoors 2.8, cluttered 3.5 (default 2.2). A higher number makes the same signal read as a shorter distance.

EXPORT CSV
Saves every device to a CSV in the app's files folder on the phone. A message shows the exact path. Newer Android versions hide that folder from file managers, so copy it to a computer with adb pull.

LIMITS
- Distance is an estimate. Walls, bodies, pockets, and phone orientation can move it by a factor of two or more. Use it as hot or cold, not as a tape measure.
- Most phones and accessories use rotating random addresses, so one physical device can appear as several rows over time. Use fp to spot them.
- Only devices that are advertising show up. A device connected to another phone often stops advertising.
- Everything stays on this phone, in a local database. Use the app to find your own gear or to check what is around you, not to track other people.

ABOUT
BleScout, 2026 Paul Swonger
https://github.com/smokeluce/BleScout
Bug reports, questions, and ideas: open an issue on GitHub.
""";
}
