using System.Security.Cryptography;
using System.Text;

namespace BleScout.Core;

public static class Fingerprint
{
    /// <summary>First address byte top bits: 11 = random static, 01 = resolvable private, else public/NRPA (ambiguous).</summary>
    public static AddressHint HintFor(string address)
    {
        if (address.Length < 2 || !byte.TryParse(address.AsSpan(0, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
            return AddressHint.PublicOrNonResolvable;
        return (b >> 6) switch
        {
            0b11 => AddressHint.RandomStatic,
            0b01 => AddressHint.ResolvablePrivate,
            _ => AddressHint.PublicOrNonResolvable
        };
    }

    /// <summary>Hash of the exact payload (changes if any byte changes).</summary>
    public static string PayloadHash(byte[] raw) =>
        Convert.ToHexString(SHA256.HashData(raw))[..16];

    /// <summary>Address-independent device-type hash: company ID + first mfr bytes + sorted service UUIDs.
    /// Survives MAC rotation, so it groups "same kind of device" even with random addresses.</summary>
    public static string Type(Advertisement a)
    {
        var sb = new StringBuilder();
        sb.Append(a.CompanyId?.ToString("X4") ?? "none").Append('|');
        if (a.MfrPrefix is { Length: > 0 }) sb.Append(Convert.ToHexString(a.MfrPrefix));
        sb.Append('|').Append(string.Join(",", a.ServiceUuids.OrderBy(x => x, StringComparer.Ordinal)));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())))[..12];
    }
}
