using Android.Bluetooth;
using Android.Bluetooth.LE;
using Android.Content;
using BleScout.Core;

namespace BleScout.Android;

public sealed class AndroidScanner : ScanCallback, IScanner
{
    private readonly BluetoothLeScanner? _scanner;
    public event Action<Advertisement>? Advertised;
    public bool IsScanning { get; private set; }

    public AndroidScanner(Context ctx)
    {
        var mgr = (BluetoothManager?)ctx.GetSystemService(Context.BluetoothService);
        _scanner = mgr?.Adapter?.BluetoothLeScanner;
    }

    public void Start()
    {
        if (IsScanning || _scanner is null) return;
        // One long-running scan: Android throttles repeated start/stop (~5 per 30s).
        var settings = new ScanSettings.Builder()!.SetScanMode(global::Android.Bluetooth.LE.ScanMode.LowLatency)!.Build();
        _scanner.StartScan(null, settings, this);
        IsScanning = true;
    }

    public void Stop()
    {
        if (!IsScanning) return;
        _scanner?.StopScan(this);
        IsScanning = false;
    }

    public override void OnScanResult(ScanCallbackType callbackType, ScanResult? result)
    {
        if (result?.Device?.Address is not { } addr) return;
        var rec = result.ScanRecord;
        var raw = rec?.GetBytes() ?? Array.Empty<byte>();

        int? company = null; byte[]? prefix = null;
        var mfr = rec?.ManufacturerSpecificData;
        if (mfr is { } && mfr.Size() > 0)
        {
            company = mfr.KeyAt(0);
            var bytes = rec?.GetManufacturerSpecificData(company.Value);
            if (bytes is { Length: > 0 }) prefix = bytes.Take(2).ToArray();
        }

        var uuids = rec?.ServiceUuids?.Select(u => u.Uuid?.ToString() ?? "").Where(s => s.Length > 0).ToList()
                    ?? new List<string>();
        int? tx = rec is { TxPowerLevel: > -127 and < 127 } ? rec.TxPowerLevel : null;

        Advertised?.Invoke(new Advertisement(addr, result.Rssi, rec?.DeviceName, company, prefix, uuids, tx, raw));
    }

    public override void OnScanFailed(ScanFailure errorCode) =>
        global::Android.Util.Log.Error("BleScout", $"Scan failed: {errorCode}");
}
