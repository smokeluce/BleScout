namespace BleScout.Core;

/// <summary>Devices sharing a type fingerprint, collapsed into one row.
/// Same fingerprint = same kind of device; with rotating addresses it is
/// often literally the same physical device seen under several addresses.</summary>
public sealed class DeviceGroup
{
    public required string TypeFingerprint { get; init; }
    /// <summary>Strongest member; drives distance/signal display and the track screen.</summary>
    public required DeviceRecord Representative { get; init; }
    public required IReadOnlyList<DeviceRecord> Members { get; init; }
    public int AddressCount => Members.Count;
    public int TotalSeen => Members.Sum(m => m.SeenCount);
    public DateTime LastSeen => Members.Max(m => m.LastSeen);
    public string? Name => Members.Select(m => m.Name).FirstOrDefault(n => !string.IsNullOrEmpty(n));
}

public static class Grouping
{
    public static IReadOnlyList<DeviceGroup> ByFingerprint(IEnumerable<DeviceRecord> devices) =>
        devices
            .GroupBy(d => d.TypeFingerprint)
            .Select(g =>
            {
                var members = g.OrderByDescending(d => d.SmoothedRssi).ToList();
                return new DeviceGroup
                {
                    TypeFingerprint = g.Key,
                    Representative = members[0],
                    Members = members
                };
            })
            .OrderByDescending(g => g.Representative.SmoothedRssi)
            .ToList();
}
