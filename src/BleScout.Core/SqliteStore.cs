using System.Collections.Concurrent;
using System.Text;
using Microsoft.Data.Sqlite;

namespace BleScout.Core;

/// <summary>Batched SQLite writer: enqueue per advertisement, flush in one transaction on a timer.</summary>
public sealed class SqliteStore : IDisposable
{
    private readonly SqliteConnection _db;
    private readonly ConcurrentQueue<Observation> _queue = new();
    private readonly Timer _timer;
    private readonly object _lock = new();

    public SqliteStore(string path)
    {
        _db = new SqliteConnection($"Data Source={path}");
        _db.Open();
        using var cmd = _db.CreateCommand();
        cmd.CommandText = @"
PRAGMA journal_mode=WAL;
CREATE TABLE IF NOT EXISTS devices(
  address TEXT PRIMARY KEY, hint INTEGER, name TEXT, company_id INTEGER, service_uuids TEXT,
  tx_power INTEGER, payload_hash TEXT, type_fingerprint TEXT, raw_adv BLOB,
  last_rssi INTEGER, max_rssi INTEGER, first_seen TEXT, last_seen TEXT, seen_count INTEGER);
CREATE TABLE IF NOT EXISTS sightings(
  id INTEGER PRIMARY KEY AUTOINCREMENT, address TEXT, rssi INTEGER, ts TEXT);
CREATE INDEX IF NOT EXISTS ix_sightings_addr ON sightings(address);";
        cmd.ExecuteNonQuery();
        _timer = new Timer(_ => Flush(), null, 1500, 1500);
    }

    public void Enqueue(Observation o) => _queue.Enqueue(o);

    public void Flush()
    {
        if (_queue.IsEmpty) return;
        lock (_lock)
        {
            using var tx = _db.BeginTransaction();
            using var up = _db.CreateCommand();
            up.Transaction = tx;
            up.CommandText = @"
INSERT INTO devices VALUES($a,$h,$n,$c,$s,$t,$p,$f,$r,$rssi,$rssi,$ts,$ts,1)
ON CONFLICT(address) DO UPDATE SET
  name=COALESCE(excluded.name,devices.name),
  company_id=COALESCE(excluded.company_id,devices.company_id),
  service_uuids=excluded.service_uuids, tx_power=COALESCE(excluded.tx_power,devices.tx_power),
  payload_hash=excluded.payload_hash, type_fingerprint=excluded.type_fingerprint, raw_adv=excluded.raw_adv,
  last_rssi=excluded.last_rssi, max_rssi=MAX(devices.max_rssi,excluded.max_rssi),
  last_seen=excluded.last_seen, seen_count=devices.seen_count+1;";
            using var ins = _db.CreateCommand();
            ins.Transaction = tx;
            ins.CommandText = "INSERT INTO sightings(address,rssi,ts) VALUES($a,$rssi,$ts)";
            while (_queue.TryDequeue(out var o))
            {
                up.Parameters.Clear(); ins.Parameters.Clear();
                var ts = o.Utc.ToString("O");
                up.Parameters.AddWithValue("$a", o.Address);
                up.Parameters.AddWithValue("$h", (int)o.Hint);
                up.Parameters.AddWithValue("$n", (object?)o.Name ?? DBNull.Value);
                up.Parameters.AddWithValue("$c", (object?)o.CompanyId ?? DBNull.Value);
                up.Parameters.AddWithValue("$s", o.ServiceUuids);
                up.Parameters.AddWithValue("$t", (object?)o.TxPower ?? DBNull.Value);
                up.Parameters.AddWithValue("$p", o.PayloadHash);
                up.Parameters.AddWithValue("$f", o.TypeFingerprint);
                up.Parameters.AddWithValue("$r", o.Raw);
                up.Parameters.AddWithValue("$rssi", o.Rssi);
                up.Parameters.AddWithValue("$ts", ts);
                up.ExecuteNonQuery();
                ins.Parameters.AddWithValue("$a", o.Address);
                ins.Parameters.AddWithValue("$rssi", o.Rssi);
                ins.Parameters.AddWithValue("$ts", ts);
                ins.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    /// <summary>Exports devices to CSV. unnamedOnly filters to devices that never advertised a name.</summary>
    public void ExportCsv(string path, bool unnamedOnly)
    {
        Flush();
        lock (_lock)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT address,hint,name,company_id,service_uuids,tx_power,payload_hash,type_fingerprint,last_rssi,max_rssi,first_seen,last_seen,seen_count FROM devices"
                + (unnamedOnly ? " WHERE name IS NULL OR name=''" : "") + " ORDER BY max_rssi DESC";
            using var r = cmd.ExecuteReader();
            using var w = new StreamWriter(path, false, new UTF8Encoding(false));
            w.WriteLine("address,addr_hint,name,company_id,service_uuids,tx_power,payload_hash,type_fingerprint,last_rssi,max_rssi,first_seen,last_seen,seen_count");
            while (r.Read())
            {
                var f = new string[r.FieldCount];
                for (int i = 0; i < f.Length; i++)
                {
                    var s = r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i), System.Globalization.CultureInfo.InvariantCulture) ?? "";
                    f[i] = s.Contains(',') || s.Contains('"') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
                }
                w.WriteLine(string.Join(",", f));
            }
        }
    }

    public void Dispose() { _timer.Dispose(); Flush(); _db.Dispose(); }
}
