namespace BleScout.Core;

/// <summary>RSSI -> rough distance. Log-distance path-loss model; indoors it is only good for hot/cold.</summary>
public static class Ranging
{
    /// <summary>Global environment factor used when none is passed. The track screen cycles it.</summary>
    public static double PathLoss { get; set; } = 2.2;

    /// <summary>
    /// Reference RSSI at 1 m is assumed to be -59 dBm for a 0 dBm transmitter, shifted by the advertised
    /// TX power when present (note: advertised TX power is radiated power, not the 1 m reading).
    /// pathLoss: ~2.0 open air, 2.5-3.5 indoors.
    /// </summary>
    public static double EstimateMeters(int smoothedRssi, int? txPower, double? pathLoss = null)
    {
        int tx = Math.Clamp(txPower ?? 0, -30, 20);
        double at1m = -59 + tx;
        double m = Math.Pow(10, (at1m - smoothedRssi) / (10 * (pathLoss ?? PathLoss)));
        return Math.Clamp(m, 0.1, 99);
    }

    public static string Bucket(double meters) =>
        meters < 1 ? "very close" : meters < 4 ? "near" : meters < 12 ? "mid" : "far";
}
