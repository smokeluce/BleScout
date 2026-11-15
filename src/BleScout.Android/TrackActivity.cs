using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;
using BleScout.Core;

namespace BleScout.Android;

[Activity(Label = "Track", Theme = "@android:style/Theme.DeviceDefault.NoActionBar",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
public class TrackActivity : Activity
{
    private static readonly (string Name, double N)[] Envs =
        { ("default", 2.2), ("open air", 2.0), ("indoors", 2.8), ("cluttered", 3.5) };
    private static int _envIdx;

    private DeviceRecord? _rec;
    private TextView? _title, _dist, _bucket, _trend, _info;
    private SparkView? _spark;
    private Button? _env;
    private System.Threading.Timer? _timer;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var addr = Intent?.GetStringExtra("addr");
        _rec = addr is null ? null : Shared.Tracker?.TryGet(addr);
        if (_rec is null) { Finish(); return; }

        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);

        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetBackgroundColor(MainActivity.Bg);
        root.SetPadding(32, 64, 32, 32);

        _title = Text(15, MainActivity.Dim);
        _title.SetTypeface(Typeface.Monospace, TypefaceStyle.Normal);
        _dist = Text(64, MainActivity.Fg);
        _bucket = Text(18, MainActivity.Accent);
        _trend = Text(22, MainActivity.Fg);
        _spark = new SparkView(this);
        _info = Text(13, MainActivity.Dim);

        _env = new Button(this);
        _env.SetAllCaps(false);
        _env.Click += (_, _) =>
        {
            _envIdx = (_envIdx + 1) % Envs.Length;
            Ranging.PathLoss = Envs[_envIdx].N;
            UpdateEnvLabel();
        };
        UpdateEnvLabel();

        var back = new Button(this) { Text = "Back" };
        back.Click += (_, _) => Finish();

        root.AddView(_title);
        root.AddView(_dist);
        root.AddView(_bucket);
        root.AddView(_trend);
        root.AddView(_spark, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 420));
        root.AddView(_info);
        root.AddView(_env);
        root.AddView(back);
        SetContentView(root);

        _title.Text = _rec.Address;
        _timer = new System.Threading.Timer(_ => RunOnUiThread(Refresh), null, 0, 500);
    }

    private TextView Text(float size, Color color)
    {
        var t = new TextView(this) { TextSize = size };
        t.SetTextColor(color);
        t.SetPadding(0, 8, 0, 8);
        return t;
    }

    private void UpdateEnvLabel() =>
        _env!.Text = $"Environment: {Envs[_envIdx].Name} ({Envs[_envIdx].N:0.0}) - tap to change";

    private void Refresh()
    {
        var r = _rec;
        if (r is null || _dist is null) return;
        var h = r.HistorySnapshot();

        _dist.Text = r.DistanceMeters < 1 ? "<1 m" : $"~{r.DistanceMeters:0.0} m";
        _bucket!.Text = Ranging.Bucket(r.DistanceMeters).ToUpperInvariant();
        var (text, color) = TrendOf(h);
        _trend!.Text = text;
        _trend.SetTextColor(color);
        _spark!.SetData(h);

        var age = (int)(DateTime.UtcNow - r.LastSeen).TotalSeconds;
        _info!.Text =
            $"{(string.IsNullOrEmpty(r.Name) ? "<no name>" : r.Name)}  co={(r.CompanyId?.ToString("X4") ?? "-")}  fp={r.TypeFingerprint}\n" +
            $"Signal {r.SmoothedRssi} dBm (last {r.LastRssi}, max {r.MaxRssi})\n" +
            $"{r.Hint}  heard x{r.SeenCount}  {(age > 5 ? $"NOT HEARD FOR {age}s" : "live")}\n" +
            $"First seen {r.FirstSeen.ToLocalTime():HH:mm:ss}";
    }

    private static (string, Color) TrendOf(int[] h)
    {
        if (h.Length < 20) return ("gathering data...", MainActivity.Dim);
        double recent = h[^10..].Average();
        double before = h[^20..^10].Average();
        double diff = recent - before;
        if (diff >= 2) return ("▲ getting closer", Color.ParseColor("#66BB6A"));
        if (diff <= -2) return ("▼ moving away", Color.ParseColor("#EF5350"));
        return ("● steady", MainActivity.Fg);
    }

    protected override void OnDestroy() { _timer?.Dispose(); base.OnDestroy(); }
}

internal sealed class SparkView : View
{
    private int[] _data = Array.Empty<int>();
    private readonly Paint _line = new() { StrokeWidth = 5, AntiAlias = true };
    private readonly Paint _grid = new() { StrokeWidth = 1 };

    public SparkView(Context ctx) : base(ctx)
    {
        _line.Color = MainActivity.Accent;
        _grid.Color = Color.ParseColor("#2A2A2A");
    }

    public void SetData(int[] d) { _data = d; Invalidate(); }

    protected override void OnDraw(Canvas? canvas)
    {
        base.OnDraw(canvas);
        if (canvas is null) return;
        float w = Width, h = Height;
        for (int i = 1; i < 4; i++) canvas.DrawLine(0, h * i / 4, w, h * i / 4, _grid);
        if (_data.Length < 2) return;

        float step = w / (DeviceRecord.HistoryLength - 1);
        float X(int i) => w - (_data.Length - 1 - i) * step;
        float Y(int rssi) => h - (Math.Clamp(rssi, -100, -30) + 100) / 70f * h;
        for (int i = 1; i < _data.Length; i++)
            canvas.DrawLine(X(i - 1), Y(_data[i - 1]), X(i), Y(_data[i]), _line);
    }
}
