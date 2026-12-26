using BleScout.Core;
using Xunit;

namespace BleScout.Core.Tests;

public class FingerprintTests
{
    private static Advertisement Ad(string addr = "AA:BB:CC:DD:EE:FF", int? co = 0x004C,
        byte[]? mfr = null, params string[] uuids) =>
        new(addr, -60, null, co, mfr ?? new byte[] { 0x02, 0x15 }, uuids, null, new byte[] { 1, 2, 3 });

    [Fact]
    public void Type_SurvivesAddressRotation()
    {
        var a = Fingerprint.Type(Ad("11:22:33:44:55:66"));
        var b = Fingerprint.Type(Ad("77:88:99:AA:BB:CC"));
        Assert.Equal(a, b);
    }

    [Fact]
    public void Type_DiffersByCompany()
    {
        Assert.NotEqual(Fingerprint.Type(Ad(co: 0x004C)), Fingerprint.Type(Ad(co: 0x0006)));
    }

    [Fact]
    public void Type_UuidOrderDoesNotMatter()
    {
        var a = Fingerprint.Type(Ad(uuids: new[] { "180F", "180A" }));
        var b = Fingerprint.Type(Ad(uuids: new[] { "180A", "180F" }));
        Assert.Equal(a, b);
    }

    [Theory]
    [InlineData("C0:00:00:00:00:00", AddressHint.RandomStatic)]
    [InlineData("40:00:00:00:00:00", AddressHint.ResolvablePrivate)]
    [InlineData("00:11:22:33:44:55", AddressHint.PublicOrNonResolvable)]
    [InlineData("garbage", AddressHint.PublicOrNonResolvable)]
    public void HintFor_ReadsTopBits(string addr, AddressHint expected) =>
        Assert.Equal(expected, Fingerprint.HintFor(addr));
}

public class RangingTests
{
    [Fact]
    public void Estimate_AtReferenceRssi_IsAboutOneMeter() =>
        Assert.InRange(Ranging.EstimateMeters(-59, 0, 2.0), 0.9, 1.1);

    [Fact]
    public void Estimate_WeakerSignal_IsFarther() =>
        Assert.True(Ranging.EstimateMeters(-80, 0, 2.0) > Ranging.EstimateMeters(-60, 0, 2.0));

    [Fact]
    public void Estimate_Clamps()
    {
        Assert.Equal(0.1, Ranging.EstimateMeters(0, 20, 2.0));
        Assert.Equal(99, Ranging.EstimateMeters(-200, -30, 2.0));
    }

    [Theory]
    [InlineData(0.5, "very close")]
    [InlineData(2.0, "near")]
    [InlineData(8.0, "mid")]
    [InlineData(30.0, "far")]
    public void Bucket_Boundaries(double m, string expected) =>
        Assert.Equal(expected, Ranging.Bucket(m));
}

public class GroupingTests
{
    private static DeviceRecord Rec(string addr, string fp, int rssi, int seen = 1, string? name = null)
    {
        var d = new DeviceRecord
        {
            Address = addr, TypeFingerprint = fp, LastRssi = rssi, MaxRssi = rssi,
            SeenCount = seen, Name = name, FirstSeen = DateTime.UtcNow, LastSeen = DateTime.UtcNow
        };
        d.AddRssi(rssi);
        return d;
    }

    [Fact]
    public void ByFingerprint_CollapsesRotatingAddresses()
    {
        var groups = Grouping.ByFingerprint(new[]
        {
            Rec("11:11:11:11:11:11", "FP1", -50, seen: 10),
            Rec("22:22:22:22:22:22", "FP1", -70, seen: 5),
            Rec("33:33:33:33:33:33", "FP2", -60, seen: 3),
        });
        Assert.Equal(2, groups.Count);
        var g = groups.Single(x => x.TypeFingerprint == "FP1");
        Assert.Equal(2, g.AddressCount);
        Assert.Equal(15, g.TotalSeen);
        Assert.Equal("11:11:11:11:11:11", g.Representative.Address); // strongest wins
    }

    [Fact]
    public void ByFingerprint_OrdersByStrongestMember()
    {
        var groups = Grouping.ByFingerprint(new[]
        {
            Rec("11:11:11:11:11:11", "WEAK", -85),
            Rec("22:22:22:22:22:22", "STRONG", -45),
        });
        Assert.Equal("STRONG", groups[0].TypeFingerprint);
    }

    [Fact]
    public void Group_NameFallsBackToAnyMember()
    {
        var groups = Grouping.ByFingerprint(new[]
        {
            Rec("11:11:11:11:11:11", "FP1", -50),
            Rec("22:22:22:22:22:22", "FP1", -70, name: "Tracker"),
        });
        Assert.Equal("Tracker", groups[0].Name);
    }
}
