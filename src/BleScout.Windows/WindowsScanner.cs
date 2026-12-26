using BleScout.Core;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Storage.Streams;

namespace BleScout.Windows;

/// <summary>Windows BLE advertisement watcher behind the same IScanner seam as Android.</summary>
public sealed class WindowsScanner : IScanner
{
    private readonly BluetoothLEAdvertisementWatcher _watcher = new()
    {
        ScanningMode = BluetoothLEScanningMode.Active
    };

    public event Action<Advertisement>? Advertised;
    public bool IsScanning { get; private set; }

    public WindowsScanner()
    {
        _watcher.Received += OnReceived;
        _watcher.Stopped += (_, e) =>
        {
            IsScanning = false;
            Console.Error.WriteLine($"Watcher stopped: {e.Error}");
        };
    }

    public void Start()
    {
        if (IsScanning) return;
        _watcher.Start();
        IsScanning = true;
    }

    public void Stop()
    {
        if (!IsScanning) return;
        _watcher.Stop();
        IsScanning = false;
    }

    private void OnReceived(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementReceivedEventArgs args)
    {
        var adv = args.Advertisement;
        var addr = string.Join(":", BitConverter.GetBytes(args.BluetoothAddress).Take(6).Reverse()
            .Select(b => b.ToString("X2")));

        int? company = null; byte[]? prefix = null;
        if (adv.ManufacturerData.Count > 0)
        {
            var m = adv.ManufacturerData[0];
            company = m.CompanyId;
            var bytes = ReadBuffer(m.Data);
            if (bytes.Length > 0) prefix = bytes.Take(2).ToArray();
        }

        var uuids = adv.ServiceUuids.Select(u => u.ToString()).ToList();
        int? tx = args.TransmitPowerLevelInDBm;
        var raw = Array.Empty<byte>(); // Windows does not expose the raw advertisement payload.

        Advertised?.Invoke(new Advertisement(
            addr, args.RawSignalStrengthInDBm,
            string.IsNullOrEmpty(adv.LocalName) ? null : adv.LocalName,
            company, prefix, uuids, tx, raw));
    }

    private static byte[] ReadBuffer(IBuffer buffer)
    {
        var bytes = new byte[buffer.Length];
        using var reader = DataReader.FromBuffer(buffer);
        reader.ReadBytes(bytes);
        return bytes;
    }
}
