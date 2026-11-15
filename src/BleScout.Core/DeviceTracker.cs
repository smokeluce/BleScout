using System.Collections.Concurrent;

namespace BleScout.Core;

/// <summary>Platform-neutral glue: scanner -> live dictionary + SQLite. Reuse unchanged for the Windows scanner.</summary>
public sealed class DeviceTracker
{
    private readonly ConcurrentDictionary<string, DeviceRecord> _devices = new();
    private readonly SqliteStore _store;

    public DeviceTracker(IScanner scanner, SqliteStore store)
    {
        _store = store;
        scanner.Advertised += OnAdvertised;
    }

    public SqliteStore Store => _store;

    public DeviceRecord? TryGet(string address) => _devices.TryGetValue(address, out var d) ? d : null;

    public IReadOnlyList<DeviceRecord> Snapshot(bool unnamedOnly) =>
        _devices.Values
            .Where(d => !unnamedOnly || string.IsNullOrEmpty(d.Name))
            .OrderByDescending(d => d.LastRssi)
            .ToList();

    private void OnAdvertised(Advertisement a)
    {
        var now = DateTime.UtcNow;
        var hint = Fingerprint.HintFor(a.Address);
        var typeFp = Fingerprint.Type(a);
        var uuids = string.Join(";", a.ServiceUuids);

        _devices.AddOrUpdate(a.Address,
            _ =>
            {
                var rec = new DeviceRecord
                {
                    Address = a.Address, Hint = hint, Name = a.Name, CompanyId = a.CompanyId, ServiceUuids = uuids,
                    TxPower = a.TxPower, TypeFingerprint = typeFp, LastRssi = a.Rssi, MaxRssi = a.Rssi,
                    SeenCount = 1, FirstSeen = now, LastSeen = now
                };
                rec.AddRssi(a.Rssi);
                return rec;
            },
            (_, d) =>
            {
                lock (d)
                {
                    if (!string.IsNullOrEmpty(a.Name)) d.Name = a.Name;
                    d.CompanyId ??= a.CompanyId;
                    d.ServiceUuids = uuids; d.TxPower ??= a.TxPower; d.TypeFingerprint = typeFp;
                    d.LastRssi = a.Rssi; d.MaxRssi = Math.Max(d.MaxRssi, a.Rssi);
                    d.SeenCount++; d.LastSeen = now;
                    d.AddRssi(a.Rssi);
                }
                return d;
            });

        _store.Enqueue(new Observation(a.Address, hint, a.Name, a.CompanyId, uuids, a.TxPower,
            Fingerprint.PayloadHash(a.Raw), typeFp, a.Raw, a.Rssi, now));
    }
}
