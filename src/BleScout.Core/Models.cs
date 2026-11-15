namespace BleScout.Core;

/// <summary>Best-effort guess from the address bits. Android does not expose the real address type.</summary>
public enum AddressHint { PublicOrNonResolvable, RandomStatic, ResolvablePrivate }

/// <summary>Raw advertisement as emitted by a platform scanner.</summary>
public sealed record Advertisement(
    string Address, int Rssi, string? Name, int? CompanyId, byte[]? MfrPrefix,
    IReadOnlyList<string> ServiceUuids, int? TxPower, byte[] Raw);

/// <summary>One processed sighting, written to SQLite.</summary>
public sealed record Observation(
    string Address, AddressHint Hint, string? Name, int? CompanyId, string ServiceUuids,
    int? TxPower, string PayloadHash, string TypeFingerprint, byte[] Raw, int Rssi, DateTime Utc);

/// <summary>Aggregated per-device state for the live UI.</summary>
public sealed class DeviceRecord
{
    public string Address { get; init; } = "";
    public AddressHint Hint { get; set; }
    public string? Name { get; set; }
    public int? CompanyId { get; set; }
    public string ServiceUuids { get; set; } = "";
    public int? TxPower { get; set; }
    public string TypeFingerprint { get; set; } = "";
    public int LastRssi { get; set; }
    public int MaxRssi { get; set; }
    public int SeenCount { get; set; }
    public DateTime FirstSeen { get; set; }
    public DateTime LastSeen { get; set; }

    /// <summary>Median of the last few RSSI samples. Much steadier than LastRssi.</summary>
    public int SmoothedRssi { get; private set; }
    /// <summary>Rough distance guess from SmoothedRssi. Treat as hot/cold, not a tape measure.</summary>
    public double DistanceMeters { get; private set; }

    private readonly Queue<int> _recent = new();
    private readonly Queue<int> _history = new();
    public const int HistoryLength = 60;

    /// <summary>Last ~60 raw RSSI samples, oldest first (for the track screen sparkline and trend).</summary>
    public int[] HistorySnapshot() { lock (this) return _history.ToArray(); }

    /// <summary>Call under the record's lock, after TxPower is up to date.</summary>
    public void AddRssi(int rssi)
    {
        _history.Enqueue(rssi);
        while (_history.Count > HistoryLength) _history.Dequeue();
        _recent.Enqueue(rssi);
        while (_recent.Count > 8) _recent.Dequeue();
        var sorted = _recent.OrderBy(x => x).ToArray();
        SmoothedRssi = sorted[sorted.Length / 2];
        DistanceMeters = Ranging.EstimateMeters(SmoothedRssi, TxPower);
    }
}

public interface IScanner
{
    event Action<Advertisement>? Advertised;
    bool IsScanning { get; }
    void Start();
    void Stop();
}
