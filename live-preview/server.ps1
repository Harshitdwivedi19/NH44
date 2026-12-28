param(
    [int]$Port = 4444,
    [int]$NpcCount = 1200,
    [string]$DllPath = "",
    [string]$WeightsPath = ""
)

$ErrorActionPreference = "Stop"

if (-not $DllPath) {
    $candidates = @(
        (Join-Path $PSScriptRoot "..\nh44-sim\dist\nh44_sim.dll"),
        (Join-Path $PSScriptRoot "..\NH44\Assets\Plugins\x86_64\nh44_sim.dll")
    )
    foreach ($c in $candidates) {
        if (Test-Path $c) {
            $DllPath = (Resolve-Path $c).Path
            break
        }
    }
    if (-not $DllPath) {
        throw "Could not locate nh44_sim.dll. Pass -DllPath or build nh44-sim\dist\nh44_sim.dll."
    }
}

if (-not $WeightsPath) {
    $wCandidates = @(
        (Join-Path $PSScriptRoot "..\NH44\Assets\StreamingAssets\nh44_mlp_weights.bin"),
        (Join-Path $PSScriptRoot "..\training\nh44_mlp_weights.bin")
    )
    foreach ($wc in $wCandidates) {
        if (Test-Path $wc) {
            $WeightsPath = (Resolve-Path $wc).Path
            break
        }
    }
}

$cs = @'
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

[StructLayout(LayoutKind.Sequential)]
public struct NpcState
{
    public uint id;
    public uint age;
    public uint home_city;
    public uint work_city;
    public uint occupation;
    public uint activity;
    public uint employed;
    public uint owns_car;
    public uint goal;
    public uint reserved;
    public long monthly_salary_inr;
    public long bank_balance_inr;
    public long monthly_rent_inr;
    public float happiness;
    public float energy;
    public float hunger;
    public float pos_x;
    public float pos_z;
    public float target_x;
    public float target_z;
    public float speed_mps;
}

[StructLayout(LayoutKind.Sequential)]
public struct PolicyState
{
    public float fuel_price_mult;
    public float property_price_mult;
    public float expressway_speed_mult;
    public uint karnal_it_park;
    public uint recession_active;
    public uint reserved;
}

[StructLayout(LayoutKind.Sequential)]
public struct WorldSummary
{
    public uint minute_of_day;
    public uint day;
    public uint npc_count;
    public uint employed_count;
    public uint commuting_count;
    public uint car_owners;
    public uint karnal_residents;
    public uint karnal_workers;
    public float avg_happiness;
    public float reserved;
    public long avg_bank_balance_inr;
}

public static class Nh44SimHost
{
    private const string DllName = "nh44_sim.dll";
    private const int NnIn = 64;
    private const int NnH1 = 64;
    private const int NnH2 = 32;
    private const int NnOut = 24;
    private const int NnTotalParams = 7032;

    private static readonly string[] NnActionNames = new string[] {
        "Idle", "Walk", "Work", "Rest", "Eat", "Shop",
        "Greet", "Converse", "Assist", "Avoid", "Follow", "Report",
        "Investigate", "Flee", "Hide", "Defend", "Attack", "Surrender",
        "Observe Anomaly", "Approach Structure", "Retreat (Magic)",
        "Seek Protection", "Use Ability", "Explore Dungeon"
    };

    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr LoadLibrary(string lpFileName);
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)] public static extern uint nh44_abi_version();
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)] public static extern float nh44_city_coord_x(uint city_id);
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)] public static extern float nh44_city_coord_z(uint city_id);
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)] public static extern void nh44_default_policy(out PolicyState p);
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)] public static extern uint nh44_init_npcs([In, Out] NpcState[] npcs, UIntPtr len, ulong seed);
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)] public static extern WorldSummary nh44_step_npcs([In, Out] NpcState[] npcs, UIntPtr len, ref PolicyState policy, uint day, uint minute_of_day, float dt_minutes);
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)] public static extern uint nh44_neural_param_count();
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)] public static extern uint nh44_nlod_tier(float distance_m, uint is_important);
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)] public static extern uint nh44_neural_init_baseline_weights([In, Out] float[] weights, UIntPtr len);
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)] public static extern uint nh44_neural_infer_single(
        [In] float[] features, UIntPtr features_len,
        [In] float[] weights, UIntPtr weights_len,
        [Out] float[] out_h1, UIntPtr h1_len,
        [Out] float[] out_h2, UIntPtr h2_len,
        [Out] float[] out_logits, UIntPtr logits_len,
        [Out] float[] out_probs, UIntPtr probs_len);
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)] public static extern int blood_thread_enter();
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)] public static extern void blood_thread_leave();

    private static readonly object Sync = new object();
    private static NpcState[] _npcs;
    private static PolicyState _policy;
    private static uint _day = 1;
    private static float _minute = 495.0f; // 08:15 AM morning rush
    private static WorldSummary _lastSummary;
    private static double _lastTickMs;
    private static bool _initialized;

    // Neural MLP / NLOD state
    private static uint _nnParamCount;
    private static string _nnSource = "baseline";
    private static float[] _nnWeights;
    private static float[] _nnFeatures = new float[NnIn];
    private static float[] _nnH1 = new float[NnH1];
    private static float[] _nnH2 = new float[NnH2];
    private static float[] _nnLogits = new float[NnOut];
    private static float[] _nnProbs = new float[NnOut];
    private static bool _nnOverride = false;
    private static float _nnThreat = 0.05f;
    private static float _nnAnomaly = 0.05f;
    private static float _nnCuriosity = 0.50f;
    private static float _nnCourage = 0.45f;
    private static float _nnDistance = 18.0f;
    private static uint _nnImportant = 0;

    public static void Init(string dllPath, string weightsPath, int count, ulong seed)
    {
        lock (Sync)
        {
            IntPtr h = LoadLibrary(dllPath);
            if (h == IntPtr.Zero)
                throw new InvalidOperationException("Failed to load " + dllPath);
            blood_thread_enter();
            _npcs = new NpcState[count];
            nh44_default_policy(out _policy);
            nh44_init_npcs(_npcs, (UIntPtr)count, seed);
            _day = 1;
            _minute = 495.0f;
            _lastSummary = nh44_step_npcs(_npcs, (UIntPtr)count, ref _policy, _day, (uint)_minute, 0.5f);

            _nnParamCount = nh44_neural_param_count();
            int wLen = (int)Math.Max(_nnParamCount, (uint)NnTotalParams);
            _nnWeights = new float[wLen];
            if (!string.IsNullOrEmpty(weightsPath) && File.Exists(weightsPath))
            {
                byte[] raw = File.ReadAllBytes(weightsPath);
                if (raw.Length == wLen * sizeof(float))
                {
                    Buffer.BlockCopy(raw, 0, _nnWeights, 0, raw.Length);
                    _nnSource = "trained";
                }
                else
                {
                    nh44_neural_init_baseline_weights(_nnWeights, (UIntPtr)wLen);
                    _nnSource = "baseline";
                }
            }
            else
            {
                nh44_neural_init_baseline_weights(_nnWeights, (UIntPtr)wLen);
                _nnSource = "baseline";
            }

            _initialized = true;
        }
    }

    public static void SetPolicy(float fuel, float prop, float speed, uint karnalIt, uint recession)
    {
        lock (Sync)
        {
            _policy.fuel_price_mult = fuel;
            _policy.property_price_mult = prop;
            _policy.expressway_speed_mult = speed;
            _policy.karnal_it_park = karnalIt;
            _policy.recession_active = recession;
        }
    }

    public static void SetNeuralLab(bool useOverride, float threat, float anomaly, float curiosity, float courage, float dist, uint important)
    {
        lock (Sync)
        {
            _nnOverride = useOverride;
            _nnThreat = Clamp01(threat);
            _nnAnomaly = Clamp01(anomaly);
            _nnCuriosity = Clamp01(curiosity);
            _nnCourage = Clamp01(courage);
            _nnDistance = Math.Max(0f, dist);
            _nnImportant = important != 0 ? 1u : 0u;
        }
    }

    public static void Shutdown()
    {
        lock (Sync)
        {
            if (_initialized)
            {
                try { blood_thread_leave(); } catch { }
                _initialized = false;
            }
        }
    }

    private static float Clamp01(float v)
    {
        return v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    private static string BuildNeuralJson(NpcState a, CultureInfo ci)
    {
        Array.Clear(_nnFeatures, 0, _nnFeatures.Length);
        _nnFeatures[0] = Clamp01(a.hunger / 100f);
        _nnFeatures[1] = Clamp01(1f - a.energy / 100f);
        _nnFeatures[2] = 0.9f;
        _nnFeatures[8] = _nnOverride ? Clamp01(_nnThreat * 0.95f) : (_policy.recession_active != 0 ? 0.35f : 0.05f);
        _nnFeatures[10] = Clamp01(a.happiness / 100f);
        _nnFeatures[11] = _nnOverride ? _nnCuriosity : 0.50f;
        _nnFeatures[16] = 0.15f;
        _nnFeatures[17] = 0.65f;
        _nnFeatures[18] = Clamp01(_nnCourage);
        _nnFeatures[19] = 0.60f;
        _nnFeatures[24] = _nnOverride ? _nnThreat : (_policy.recession_active != 0 ? 0.30f : 0.05f);
        _nnFeatures[44] = Clamp01((a.monthly_rent_inr * _policy.property_price_mult) / Math.Max(1f, a.monthly_salary_inr) + (a.bank_balance_inr < 100000 ? 0.45f : 0.10f));
        _nnFeatures[50] = _nnOverride ? _nnAnomaly : 0.05f;
        _nnFeatures[51] = _nnOverride ? _nnAnomaly * 0.3f : 0.0f;
        _nnFeatures[58] = a.activity == 2 ? 0.7f : 0.3f;

        uint tier = nh44_nlod_tier(_nnDistance, _nnImportant);
        Stopwatch sw = Stopwatch.StartNew();
        uint action = nh44_neural_infer_single(
            _nnFeatures, (UIntPtr)NnIn,
            _nnWeights, (UIntPtr)_nnWeights.Length,
            _nnH1, (UIntPtr)NnH1,
            _nnH2, (UIntPtr)NnH2,
            _nnLogits, (UIntPtr)NnOut,
            _nnProbs, (UIntPtr)NnOut);
        sw.Stop();
        double inferUs = sw.Elapsed.TotalMilliseconds * 1000.0;

        // Pick top 5 action probabilities
        int[] order = new int[NnOut];
        for (int i = 0; i < NnOut; i++) order[i] = i;
        Array.Sort(order, (x, y) => _nnProbs[y].CompareTo(_nnProbs[x]));

        StringBuilder sb = new StringBuilder(384);
        string actName = action < NnActionNames.Length ? NnActionNames[action] : "Unknown";
        sb.AppendFormat(ci,
            "{{\"params\":{0},\"source\":\"{1}\",\"action\":{2},\"actionName\":\"{3}\",\"nlod\":{4},\"dist\":{5:F0},\"important\":{6},\"override\":{7},\"inferUs\":{8:F1},\"top\":[",
            _nnParamCount, _nnSource, action, actName, tier, _nnDistance, _nnImportant, _nnOverride ? "true" : "false", inferUs);
        for (int i = 0; i < 5; i++)
        {
            if (i > 0) sb.Append(",");
            int idx = order[i];
            sb.AppendFormat(ci, "[{0},\"{1}\",{2:F4}]", idx, NnActionNames[idx], _nnProbs[idx]);
        }
        sb.Append("]}");
        return sb.ToString();
    }

    public static string GetCitiesJson()
    {
        string[] names = new string[] {
            "Delhi", "Gurugram", "Noida", "Sonipat", "Murthal", "Panipat",
            "Karnal", "Kurukshetra", "Ambala", "Chandigarh", "Mohali", "Panchkula"
        };
        StringBuilder sb = new StringBuilder();
        sb.Append("[");
        for (int i = 0; i < names.Length; i++)
        {
            if (i > 0) sb.Append(",");
            float x = nh44_city_coord_x((uint)i);
            float z = nh44_city_coord_z((uint)i);
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "{{\"id\":{0},\"name\":\"{1}\",\"x\":{2:F1},\"z\":{3:F1} }}", i, names[i], x, z);
        }
        sb.Append("]");
        return sb.ToString();
    }

    public static string StepAndSerialize(float dtMinutes, bool advance)
    {
        lock (Sync)
        {
            if (!_initialized) return "{\"error\":\"not initialized\"}";
            if (advance && dtMinutes > 0f)
            {
                _minute += dtMinutes;
                bool crossedMidnight = false;
                if (_minute >= 1440.0f)
                {
                    _minute -= 1440.0f;
                    _day += 1;
                    crossedMidnight = true;
                }
                uint stepMinute = (uint)_minute;
                Stopwatch sw = Stopwatch.StartNew();
                if (crossedMidnight && stepMinute != 0)
                {
                    // Trigger midnight financial settlement exactly once per day
                    nh44_step_npcs(_npcs, (UIntPtr)_npcs.Length, ref _policy, _day, 0, 1.0f);
                }
                _lastSummary = nh44_step_npcs(_npcs, (UIntPtr)_npcs.Length, ref _policy, _day, stepMinute, dtMinutes);
                sw.Stop();
                _lastTickMs = sw.Elapsed.TotalMilliseconds;
            }

            NpcState a = _npcs[0];
            StringBuilder sb = new StringBuilder(_npcs.Length * 36 + 1024);
            var ci = CultureInfo.InvariantCulture;
            sb.Append("{");
            sb.AppendFormat(ci,
                "\"day\":{0},\"minute\":{1:F1},\"tickMs\":{2:F3},\"abi\":{3}," +
                "\"summary\":{{\"count\":{4},\"employed\":{5},\"commuting\":{6},\"cars\":{7},\"karnalRes\":{8},\"karnalWork\":{9},\"avgHappy\":{10:F1},\"avgBank\":{11} }}," +
                "\"policy\":{{\"fuel\":{12:F2},\"prop\":{13:F2},\"speed\":{14:F2},\"karnalIt\":{15},\"recession\":{16} }}," +
                "\"arjun\":{{\"id\":{17},\"age\":{18},\"home\":{19},\"work\":{20},\"occ\":{21},\"act\":{22},\"emp\":{23},\"car\":{24},\"sal\":{25},\"bank\":{26},\"rent\":{27},\"happy\":{28:F1},\"energy\":{29:F1},\"hunger\":{30:F1},\"x\":{31:F1},\"z\":{32:F1} }}," +
                "\"neural\":{33}," +
                "\"npcs\":[",
                _day, _minute, _lastTickMs, nh44_abi_version(),
                _lastSummary.npc_count, _lastSummary.employed_count, _lastSummary.commuting_count,
                _lastSummary.car_owners, _lastSummary.karnal_residents, _lastSummary.karnal_workers,
                _lastSummary.avg_happiness, _lastSummary.avg_bank_balance_inr,
                _policy.fuel_price_mult, _policy.property_price_mult, _policy.expressway_speed_mult,
                _policy.karnal_it_park, _policy.recession_active,
                a.id, a.age, a.home_city, a.work_city, a.occupation, a.activity, a.employed, a.owns_car,
                a.monthly_salary_inr, a.bank_balance_inr, a.monthly_rent_inr,
                a.happiness, a.energy, a.hunger, a.pos_x, a.pos_z,
                BuildNeuralJson(a, ci));

            for (int i = 0; i < _npcs.Length; i++)
            {
                NpcState n = _npcs[i];
                if (i > 0) sb.Append(",");
                // compact tuple: [id, x, z, act, home, work, car, emp, happy, bank, sal, age, occ]
                sb.AppendFormat(ci, "[{0},{1:F1},{2:F1},{3},{4},{5},{6},{7},{8:F0},{9},{10},{11},{12}]",
                    n.id, n.pos_x, n.pos_z, n.activity, n.home_city, n.work_city,
                    n.owns_car, n.employed, n.happiness, n.bank_balance_inr,
                    n.monthly_salary_inr, n.age, n.occupation);
            }
            sb.Append("]}");
            return sb.ToString();
        }
    }
}
'@

Add-Type -TypeDefinition $cs
[Nh44SimHost]::Init($DllPath, $WeightsPath, $NpcCount, [uint64]42)
$citiesJson = [Nh44SimHost]::GetCitiesJson()
$htmlPath = Join-Path $PSScriptRoot "index.html"

$listener = New-Object System.Net.HttpListener
$prefix = "http://localhost:$Port/"
$listener.Prefixes.Add($prefix)
$listener.Start()
Write-Output "NH44 live Blood simulation preview running at $prefix ($NpcCount NPCs via $DllPath)"

function Send-Text($ctx, $status, $contentType, $text) {
    $ctx.Response.StatusCode = $status
    $ctx.Response.ContentType = $contentType
    $ctx.Response.Headers.Add("Cache-Control", "no-store")
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($text)
    $ctx.Response.ContentLength64 = $bytes.Length
    $ctx.Response.OutputStream.Write($bytes, 0, $bytes.Length)
    $ctx.Response.OutputStream.Close()
}

$inv = [System.Globalization.CultureInfo]::InvariantCulture
try {
    while ($listener.IsListening) {
        $ctx = $listener.GetContext()
        $req = $ctx.Request
        $path = $req.Url.AbsolutePath

        try {
            if ($path -eq "/" -or $path -eq "/index.html") {
                $html = [System.IO.File]::ReadAllText($htmlPath, [System.Text.Encoding]::UTF8)
                Send-Text $ctx 200 "text/html; charset=utf-8" $html
            } elseif ($path -eq "/api/cities") {
                Send-Text $ctx 200 "application/json; charset=utf-8" $citiesJson
            } elseif ($path -eq "/api/tick") {
                $dtStr = $req.QueryString["dt"]
                $advStr = $req.QueryString["advance"]
                $dt = 2.0
                if ($dtStr) { [double]::TryParse($dtStr, [System.Globalization.NumberStyles]::Float, $inv, [ref]$dt) | Out-Null }
                $advance = ($advStr -ne "0")
                $json = [Nh44SimHost]::StepAndSerialize([float]$dt, $advance)
                Send-Text $ctx 200 "application/json; charset=utf-8" $json
            } elseif ($path -eq "/api/policy") {
                $fuel = 1.0; $prop = 1.0; $speed = 1.0; $it = 0; $rec = 0
                if ($req.QueryString["fuel"]) { [double]::TryParse($req.QueryString["fuel"], [System.Globalization.NumberStyles]::Float, $inv, [ref]$fuel) | Out-Null }
                if ($req.QueryString["prop"]) { [double]::TryParse($req.QueryString["prop"], [System.Globalization.NumberStyles]::Float, $inv, [ref]$prop) | Out-Null }
                if ($req.QueryString["speed"]) { [double]::TryParse($req.QueryString["speed"], [System.Globalization.NumberStyles]::Float, $inv, [ref]$speed) | Out-Null }
                if ($req.QueryString["karnalIt"] -eq "1") { $it = 1 }
                if ($req.QueryString["recession"] -eq "1") { $rec = 1 }
                [Nh44SimHost]::SetPolicy([float]$fuel, [float]$prop, [float]$speed, [uint32]$it, [uint32]$rec)
                Send-Text $ctx 200 "application/json; charset=utf-8" '{"ok":true}'
            } elseif ($path -eq "/api/neural") {
                $useOvr = ($req.QueryString["live"] -ne "1")
                $threat = 0.05; $anomaly = 0.05; $curiosity = 0.50; $courage = 0.45; $dist = 18.0; $imp = 0
                if ($req.QueryString["threat"]) { [double]::TryParse($req.QueryString["threat"], [System.Globalization.NumberStyles]::Float, $inv, [ref]$threat) | Out-Null }
                if ($req.QueryString["anomaly"]) { [double]::TryParse($req.QueryString["anomaly"], [System.Globalization.NumberStyles]::Float, $inv, [ref]$anomaly) | Out-Null }
                if ($req.QueryString["curiosity"]) { [double]::TryParse($req.QueryString["curiosity"], [System.Globalization.NumberStyles]::Float, $inv, [ref]$curiosity) | Out-Null }
                if ($req.QueryString["courage"]) { [double]::TryParse($req.QueryString["courage"], [System.Globalization.NumberStyles]::Float, $inv, [ref]$courage) | Out-Null }
                if ($req.QueryString["dist"]) { [double]::TryParse($req.QueryString["dist"], [System.Globalization.NumberStyles]::Float, $inv, [ref]$dist) | Out-Null }
                if ($req.QueryString["important"] -eq "1") { $imp = 1 }
                [Nh44SimHost]::SetNeuralLab($useOvr, [float]$threat, [float]$anomaly, [float]$curiosity, [float]$courage, [float]$dist, [uint32]$imp)
                Send-Text $ctx 200 "application/json; charset=utf-8" '{"ok":true}'
            } elseif ($path -eq "/api/reset") {
                [Nh44SimHost]::Init($DllPath, $WeightsPath, $NpcCount, [uint64]42)
                Send-Text $ctx 200 "application/json; charset=utf-8" '{"ok":true}'
            } else {
                Send-Text $ctx 404 "text/plain" "Not found"
            }
        } catch {
            $errJson = @{ error = $_.Exception.Message } | ConvertTo-Json -Compress
            Send-Text $ctx 500 "application/json; charset=utf-8" $errJson
        }
    }
} finally {
    [Nh44SimHost]::Shutdown()
    $listener.Close()
}
