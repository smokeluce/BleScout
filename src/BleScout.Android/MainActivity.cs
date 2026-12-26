using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Android.Widget;
using BleScout.Core;

namespace BleScout.Android;

[Activity(Label = "BleScout", MainLauncher = true, Theme = "@android:style/Theme.DeviceDefault.NoActionBar",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public class MainActivity : Activity
{
    private enum SortBy { Signal, Seen, Recent, Name }

    internal static readonly Color Bg = Color.ParseColor("#121212");
    internal static readonly Color Fg = Color.ParseColor("#E6E6E6");
    internal static readonly Color Dim = Color.ParseColor("#9AA0A6");
    internal static readonly Color Accent = Color.ParseColor("#4FC3F7");

    private AndroidScanner? _scanner;
    private DeviceTracker? _tracker;
    private ListView? _list;
    private DeviceAdapter? _adapter;
    private Switch? _unnamed;
    private Switch? _group;
    private TextView? _status;
    private Button? _toggle;
    private readonly Dictionary<SortBy, Button> _chips = new();
    private SortBy _sort = SortBy.Signal;
    private bool _desc = true;
    private System.Threading.Timer? _ui;
    private const int PermReq = 42;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetBackgroundColor(Bg);
        root.SetPadding(24, 48, 24, 24);

        var bar = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _toggle = new Button(this) { Text = "Start" };
        var export = new Button(this) { Text = "Export CSV" };
        var guide = new Button(this) { Text = "Guide" };
        guide.Click += (_, _) => ShowGuide();
        _unnamed = new Switch(this) { Text = "Unnamed only", Checked = true };
        _unnamed.SetTextColor(Fg);
        _group = new Switch(this) { Text = "Group", Checked = true };
        _group.SetTextColor(Fg);
        bar.AddView(_toggle, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        bar.AddView(export, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        bar.AddView(guide, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

        var chipBar = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        foreach (var s in Enum.GetValues<SortBy>())
        {
            var chip = new Button(this) { TextSize = 12 };
            chip.SetAllCaps(false);
            var sortBy = s;
            chip.Click += (_, _) => SetSort(sortBy);
            _chips[s] = chip;
            chipBar.AddView(chip, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        }
        UpdateChips();

        _status = new TextView(this);
        _status.SetTextColor(Dim);
        _status.SetPadding(8, 8, 8, 8);
        var statusRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        statusRow.SetGravity(GravityFlags.CenterVertical);
        statusRow.AddView(_status, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        statusRow.AddView(_group);
        statusRow.AddView(_unnamed);

        _list = new ListView(this);
        _list.Divider = new ColorDrawable(Color.ParseColor("#2A2A2A"));
        _list.DividerHeight = 2;
        _adapter = new DeviceAdapter(this);
        _list.Adapter = _adapter;
        _list.ItemClick += (_, e) =>
        {
            if (e.Position < 0 || e.Position >= _adapter!.Items.Count) return;
            var i = new Intent(this, typeof(TrackActivity));
            i.PutExtra("addr", _adapter.Items[e.Position].Representative.Address);
            StartActivity(i);
        };

        root.AddView(bar);
        root.AddView(chipBar);
        root.AddView(statusRow);
        root.AddView(_list, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));
        SetContentView(root);

        var dbPath = System.IO.Path.Combine(FilesDir!.AbsolutePath, "blescout.db");
        var store = new SqliteStore(dbPath);
        _scanner = new AndroidScanner(this);
        _tracker = new DeviceTracker(_scanner, store);
        Shared.Tracker = _tracker;

        _toggle.Click += (_, _) => { if (_scanner!.IsScanning) StopScan(); else EnsurePermsThenStart(); };
        export.Click += (_, _) =>
        {
            var dir = GetExternalFilesDir(null)!.AbsolutePath;
            var file = System.IO.Path.Combine(dir, $"devices_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            _tracker!.Store.ExportCsv(file, _unnamed!.Checked);
            Toast.MakeText(this, $"Saved: {file}", ToastLength.Long)!.Show();
        };

        _ui = new System.Threading.Timer(_ => RunOnUiThread(Refresh), null, 1000, 1000);
    }

    private void ShowGuide()
    {
        var tv = new TextView(this) { Text = Guide.Text, TextSize = 14 };
        tv.SetTextColor(Fg);
        tv.SetPadding(40, 24, 40, 24);
        tv.SetLinkTextColor(Accent);
        global::Android.Text.Util.Linkify.AddLinks(tv, global::Android.Text.Util.MatchOptions.WebUrls);
        var sv = new ScrollView(this);
        sv.AddView(tv);
        var dlg = new AlertDialog.Builder(this)!
            .SetTitle("Guide")!
            .SetView(sv)!
            .SetPositiveButton("Got it", (_, _) => { })!
            .Create()!;
        dlg.Show();
        dlg.Window?.SetBackgroundDrawable(new ColorDrawable(Color.ParseColor("#1E1E1E")));
    }

    private void SetSort(SortBy s)
    {
        if (_sort == s) _desc = !_desc;
        else { _sort = s; _desc = s != SortBy.Name; }
        UpdateChips();
        Refresh();
    }

    private void UpdateChips()
    {
        foreach (var (s, chip) in _chips)
            chip.Text = s == _sort ? $"{s} {(_desc ? "▼" : "▲")}" : s.ToString();
    }

    private void Refresh()
    {
        if (_tracker is null || _adapter is null) return;
        var rows = _tracker.Snapshot(_unnamed!.Checked);
        var groups = _group!.Checked
            ? Grouping.ByFingerprint(rows)
            : rows.Select(d => new DeviceGroup { TypeFingerprint = d.TypeFingerprint, Representative = d, Members = new[] { d } }).ToList();

        Func<DeviceGroup, object> key = _sort switch
        {
            SortBy.Seen => g => g.TotalSeen,
            SortBy.Recent => g => g.LastSeen,
            SortBy.Name => g => g.Name ?? "",
            _ => g => g.Representative.SmoothedRssi,
        };
        _adapter.Items = (_desc ? groups.OrderByDescending(key) : groups.OrderBy(key)).ToList();
        _adapter.NotifyDataSetChanged();
        _status!.Text = _group.Checked
            ? $"{groups.Count} groups · {rows.Count} addresses"
            : $"{rows.Count} devices shown";
    }

    private void EnsurePermsThenStart()
    {
        var need = Build.VERSION.SdkInt >= BuildVersionCodes.S
            ? new[] { global::Android.Manifest.Permission.BluetoothScan, global::Android.Manifest.Permission.AccessFineLocation }
            : new[] { global::Android.Manifest.Permission.AccessFineLocation };
        var missing = need.Where(p => CheckSelfPermission(p) != Permission.Granted).ToArray();
        if (missing.Length > 0) { RequestPermissions(missing, PermReq); return; }
        StartScan();
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == PermReq && grantResults.All(g => g == Permission.Granted)) StartScan();
        else Toast.MakeText(this, "Bluetooth/location permission denied", ToastLength.Long)!.Show();
    }

    private void StartScan() { _scanner!.Start(); _toggle!.Text = "Stop"; }
    private void StopScan() { _scanner!.Stop(); _toggle!.Text = "Start"; }

    protected override void OnDestroy() { _ui?.Dispose(); _scanner?.Stop(); _tracker?.Store.Dispose(); base.OnDestroy(); }
}

/// <summary>Live tracker handed from the list screen to the track screen.</summary>
internal static class Shared
{
    public static DeviceTracker? Tracker { get; set; }
}

internal sealed class DeviceAdapter : BaseAdapter<DeviceGroup>
{
    private readonly Context _ctx;
    public List<DeviceGroup> Items { get; set; } = new();

    public DeviceAdapter(Context ctx) { _ctx = ctx; }

    public override DeviceGroup this[int position] => Items[position];
    public override int Count => Items.Count;
    public override long GetItemId(int position) => position;

    public override View? GetView(int position, View? convertView, ViewGroup? parent)
    {
        var row = convertView as DeviceRow ?? new DeviceRow(_ctx);
        row.Bind(Items[position]);
        return row;
    }
}

internal sealed class DeviceRow : LinearLayout
{
    private readonly TextView _bars, _dist, _addr, _detail;

    public DeviceRow(Context ctx) : base(ctx)
    {
        Orientation = Orientation.Horizontal;
        SetPadding(16, 14, 16, 14);

        var left = new LinearLayout(ctx) { Orientation = Orientation.Vertical };
        left.SetGravity(GravityFlags.Center);
        _bars = new TextView(ctx) { TextSize = 20 };
        _dist = new TextView(ctx) { TextSize = 13 };
        _dist.SetTextColor(MainActivity.Fg);
        left.AddView(_bars);
        left.AddView(_dist);
        left.SetMinimumWidth(170);

        var right = new LinearLayout(ctx) { Orientation = Orientation.Vertical };
        right.SetPadding(20, 0, 0, 0);
        _addr = new TextView(ctx) { TextSize = 15 };
        _addr.SetTextColor(MainActivity.Fg);
        _addr.SetTypeface(Typeface.Monospace, TypefaceStyle.Normal);
        _detail = new TextView(ctx) { TextSize = 12 };
        _detail.SetTextColor(MainActivity.Dim);
        right.AddView(_addr);
        right.AddView(_detail);

        AddView(left, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        AddView(right, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
    }

    public void Bind(DeviceGroup g)
    {
        var d = g.Representative;
        int level = d.SmoothedRssi > -55 ? 4 : d.SmoothedRssi > -67 ? 3 : d.SmoothedRssi > -78 ? 2 : d.SmoothedRssi > -88 ? 1 : 0;
        _bars.Text = level == 0 ? "·" : "▂▄▆█".Substring(0, level);
        _bars.SetTextColor(Color.ParseColor(level >= 3 ? "#66BB6A" : level == 2 ? "#FFCA28" : "#EF5350"));

        _dist.Text = d.DistanceMeters < 1 ? "<1 m" : $"~{d.DistanceMeters:0.0} m";
        _addr.Text = $"{d.Address}  ·  {Ranging.Bucket(d.DistanceMeters)}";

        var age = (int)(DateTime.UtcNow - d.LastSeen).TotalSeconds;
        var groupNote = g.AddressCount > 1 ? $"  ·  {g.AddressCount} addresses" : "";
        _detail.Text =
            $"{(string.IsNullOrEmpty(g.Name) ? "<no name>" : g.Name)}  co={(d.CompanyId?.ToString("X4") ?? "-")}  fp={d.TypeFingerprint}{groupNote}\n" +
            $"{d.SmoothedRssi} dBm (max {d.MaxRssi})  {d.Hint}  x{g.TotalSeen}  {age}s ago";
    }
}
