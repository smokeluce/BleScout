using BleScout.Core;
using BleScout.Windows;

// Spike: prove Core + grouping work unchanged on Windows. Console list, refreshed every second.
var dbPath = Path.Combine(Path.GetTempPath(), "blescout-windows-spike.db");
using var store = new SqliteStore(dbPath);
var scanner = new WindowsScanner();
var tracker = new DeviceTracker(scanner, store);

Console.WriteLine("BleScout Windows spike — scanning, Ctrl+C to stop.");
scanner.Start();

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

try
{
    while (!cts.IsCancellationRequested)
    {
        await Task.Delay(1000, cts.Token);
        var rows = tracker.Snapshot(unnamedOnly: false);
        var groups = Grouping.ByFingerprint(rows);
        Console.Clear();
        Console.WriteLine($"BleScout Windows spike — {groups.Count} groups · {rows.Count} addresses");
        foreach (var g in groups.Take(20))
        {
            var d = g.Representative;
            var name = string.IsNullOrEmpty(g.Name) ? "<no name>" : g.Name;
            var extra = g.AddressCount > 1 ? $" · {g.AddressCount} addresses" : "";
            Console.WriteLine($"{d.Address}  {Ranging.Bucket(d.DistanceMeters),-10} ~{d.DistanceMeters:0.0} m  {d.SmoothedRssi} dBm  {name}  fp={g.TypeFingerprint}{extra}  x{g.TotalSeen}");
        }
    }
}
catch (TaskCanceledException) { }
scanner.Stop();
Console.WriteLine("Stopped.");
