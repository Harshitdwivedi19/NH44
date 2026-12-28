using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace NH44
{
    /// <summary>
    /// Prototype 0.1 host driving the NH-44 corridor world, autonomous NPCs,
    /// and hybrid neural MLP + NLOD inference from Blood nh44_sim.dll.
    /// </summary>
    public class Nh44WorldController : MonoBehaviour
    {
        public static readonly string[] CityNames =
        {
            "Delhi", "Gurugram", "Noida", "Sonipat", "Murthal", "Panipat",
            "Karnal", "Kurukshetra", "Ambala", "Chandigarh", "Mohali", "Panchkula"
        };

        public static readonly string[] ActivityNames =
        {
            "Resting", "Commuting to work", "Working", "Lunch break",
            "Commuting home", "Gym / Leisure", "Shopping", "Weekend travel"
        };

        [SerializeField] private int npcCount = 300;
        [SerializeField] private float minutesPerSecond = 8.0f;
        [SerializeField] private bool paused;

        public NpcState[] Npcs { get; private set; }
        public WorldSummary Summary { get; private set; }
        public PolicyState Policy;
        public uint Day { get; private set; } = 1;
        public float MinuteOfDay { get; private set; } = 495.0f; // 08:15 AM
        public double LastTickMs { get; private set; }
        public double LastNeuralInferUs { get; private set; }
        public uint AbiVersion { get; private set; }
        public bool IsPaused => paused;
        public bool NativeReady { get; private set; }
        public string NativeError { get; private set; }

        // Neural MLP / NLOD live inspection state (for Arjun Sharma, NPC #0)
        public uint NeuralParamCount { get; private set; }
        public string NeuralWeightsSource { get; private set; } = "uninitialized";
        public uint NeuralActionId { get; private set; }
        public float NeuralActionProb { get; private set; }
        public uint ArjunNlodTier { get; private set; }
        public float ArjunCameraDistance { get; private set; }
        public float[] NeuralProbs { get; private set; }
        public string NeuralPresetName { get; private set; } = "Live State";

        // Blood World Building state
        public bool WorldExportsReady { get; private set; }
        public uint LandmarkCount { get; private set; }
        public uint RoadCount { get; private set; }
        public WorldAtmosphere Atmosphere { get; private set; }
        public string NearestLandmarkName { get; private set; } = "—";
        public float NearestLandmarkDistM { get; private set; }

        // Optional AI Lab overrides for Arjun's neural observation vector
        public float LabThreat { get; set; } = -1f;
        public float LabAnomaly { get; set; } = -1f;
        public float LabCuriosity { get; set; } = -1f;
        public float LabCourage { get; set; } = 0.45f;
        public bool LabImportant { get; set; }

        private const uint ExpectedAbiVersion = 1;
        private const uint KarnalCityId = 6;
        private const uint KarnalItParkLandmarkId = 16;
        private const float MinutesPerDay = 1440.0f;
        private const float DefaultMinutesPerSecond = 8.0f;
        private const int DefaultSeed = 42;
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");

        private readonly Stopwatch _tickSw = new Stopwatch();
        private readonly Stopwatch _nnSw = new Stopwatch();

        private float[] _nnWeights;
        private float[] _nnFeatures;
        private float[] _nnH1;
        private float[] _nnH2;
        private float[] _nnLogits;
        private Transform[] _npcVisuals;
        private Renderer[] _npcRenderers;
        private uint[] _lastActivities;
        private GameObject _karnalItParkGo;
        private Transform[] _anomalyCrystals;
        private int _anomalyCount;
        private Light _sunLight;
        private MaterialPropertyBlock _mpb;
        private bool _bloodEntered;
        private Transform _worldRoot;
        private Camera _mainCam;
        private int _cameraMode; // 0 = Karnal focus, 1 = Full corridor, 2 = Follow Arjun

        private void Awake()
        {
            npcCount = Math.Max(1, npcCount);
            _mpb = new MaterialPropertyBlock();
            _mainCam = Camera.main;
            if (_mainCam != null && _mainCam.farClipPlane < 3500f)
            {
                _mainCam.farClipPlane = 3500f;
            }
            ApplyCorridorLighting();
            if (!EnsureNativeSession())
            {
                return;
            }
            BuildEnvironment();
            InitSimulation();
        }

        private bool EnsureNativeSession()
        {
            try
            {
                if (!_bloodEntered)
                {
                    int rc = Nh44Native.blood_thread_enter();
                    if (rc != 0)
                    {
                        NativeError = $"blood_thread_enter failed with code {rc}";
                        Debug.LogError($"[NH44] {NativeError}");
                        return false;
                    }
                    _bloodEntered = true;
                }
                AbiVersion = Nh44Native.nh44_abi_version();
                if (AbiVersion != ExpectedAbiVersion)
                {
                    Debug.LogWarning($"[NH44] Unexpected ABI version {AbiVersion} (expected {ExpectedAbiVersion}).");
                }
                InitNeuralBuffers();
                ProbeWorldExports();
                NativeReady = true;
                NativeError = null;
                return true;
            }
            catch (DllNotFoundException e)
            {
                NativeError = $"nh44_sim native plugin not found (Windows: Plugins/x86_64/nh44_sim.dll, macOS: Plugins/macOS/libnh44_sim.dylib): {e.Message}";
                Debug.LogError($"[NH44] {NativeError}");
                return false;
            }
            catch (Exception e)
            {
                NativeError = $"Failed to initialize Blood simulation: {e.Message}";
                Debug.LogError($"[NH44] {NativeError}");
                return false;
            }
        }

        private void ProbeWorldExports()
        {
            try
            {
                LandmarkCount = Nh44Native.nh44_world_landmark_count();
                RoadCount = Nh44Native.nh44_world_road_count();
                WorldExportsReady = LandmarkCount > 0 && RoadCount > 0;
            }
            catch (EntryPointNotFoundException)
            {
                WorldExportsReady = false;
                LandmarkCount = 0;
                RoadCount = 0;
                Debug.LogWarning("[NH44] Loaded native library lacks nh44_world_* exports; falling back to basic corridor geometry.");
            }
        }

        private void InitNeuralBuffers()
        {
            NeuralParamCount = Nh44Native.nh44_neural_param_count();
            int weightLen = (int)Math.Max(NeuralParamCount, (uint)Nh44Native.NeuralTotalParams);
            _nnWeights = new float[weightLen];
            _nnFeatures = new float[Nh44Native.NeuralInputSize];
            _nnH1 = new float[Nh44Native.NeuralHidden1Size];
            _nnH2 = new float[Nh44Native.NeuralHidden2Size];
            _nnLogits = new float[Nh44Native.NeuralOutputSize];
            NeuralProbs = new float[Nh44Native.NeuralOutputSize];

            // Load trained FP32 weights if exported to StreamingAssets, otherwise seed baseline
            string trainedPath = Path.Combine(Application.streamingAssetsPath, "nh44_mlp_weights.bin");
            if (TryLoadWeightsBinary(trainedPath, _nnWeights))
            {
                NeuralWeightsSource = "trained (.bin)";
            }
            else
            {
                uint seeded = Nh44Native.nh44_neural_init_baseline_weights(_nnWeights, (UIntPtr)_nnWeights.Length);
                NeuralWeightsSource = seeded == NeuralParamCount ? "baseline (rule-seeded)" : $"init error ({seeded})";
            }
        }

        private static bool TryLoadWeightsBinary(string path, float[] dest)
        {
            try
            {
                if (!File.Exists(path)) return false;
                byte[] raw = File.ReadAllBytes(path);
                int expectedBytes = dest.Length * sizeof(float);
                if (raw.Length != expectedBytes)
                {
                    Debug.LogWarning($"[NH44] Ignoring {path}: expected {expectedBytes} bytes, got {raw.Length}.");
                    return false;
                }
                Buffer.BlockCopy(raw, 0, dest, 0, raw.Length);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[NH44] Could not load neural weights from {path}: {e.Message}");
                return false;
            }
        }

        private void ApplyCorridorLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.SkyCool;
            RenderSettings.ambientEquatorColor = Palette.EquatorWarm;
            RenderSettings.ambientGroundColor = Palette.GroundBounce;
            var sun = FindFirstObjectByType<Light>();
            if (sun != null && sun.type == LightType.Directional)
            {
                _sunLight = sun;
                sun.color = Palette.SunWarm;
            }
        }

        private void BuildEnvironment()
        {
            _worldRoot = new GameObject("NH44_World").transform;

            // Ground plane representing the Haryana / Delhi-Chandigarh plains
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "CorridorGround";
            ground.transform.SetParent(_worldRoot);
            ground.transform.position = new Vector3(0f, 0f, 700f);
            ground.transform.localScale = new Vector3(120f, 1f, 220f);
            ground.GetComponent<Renderer>().sharedMaterial = Palette.MakeLitMaterial("M_FieldMustard", Palette.FieldMustard, 0.1f);

            var tarmacMat = Palette.MakeLitMaterial("M_Tarmac", Palette.Tarmac, 0.25f);
            if (WorldExportsReady)
            {
                for (uint r = 0; r < RoadCount; r++)
                {
                    if (Nh44Native.nh44_world_get_road(r, out RoadEdge edge) == 0) continue;
                    float width = Math.Max(7f, edge.lanes * 1.9f);
                    BuildRoadSegment(_worldRoot, $"Road_{edge.from_city}_{edge.to_city}", CityPos(edge.from_city), CityPos(edge.to_city), width, tarmacMat);
                }
            }
            else
            {
                BuildRoadSegment(_worldRoot, "NH44_Highway", new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 1480f), 14f, tarmacMat);
                BuildRoadSegment(_worldRoot, "Spur_Gurugram", CityPos(1), CityPos(0), 10f, tarmacMat);
                BuildRoadSegment(_worldRoot, "Spur_Noida", CityPos(2), CityPos(0), 10f, tarmacMat);
                BuildRoadSegment(_worldRoot, "Spur_Mohali", CityPos(10), CityPos(9), 9f, tarmacMat);
                BuildRoadSegment(_worldRoot, "Spur_Panchkula", CityPos(11), CityPos(9), 9f, tarmacMat);
            }

            var sandstoneMat = Palette.MakeLitMaterial("M_Sandstone", Palette.Sandstone, 0.2f);
            var concreteMat = Palette.MakeLitMaterial("M_Concrete", Palette.Concrete, 0.22f);
            var greenMat = Palette.MakeLitMaterial("M_HighwayGreen", Palette.HighwayGreen, 0.2f);
            var ochreMat = Palette.MakeLitMaterial("M_AccentOchre", Palette.AccentOchre, 0.35f);

            for (uint c = 0; c < CityNames.Length; c++)
            {
                Vector3 pos = CityPos(c);
                bool isKarnal = c == KarnalCityId;
                float radius = isKarnal ? 68f : 42f;
                if (WorldExportsReady && Nh44Native.nh44_world_get_city(c, out CityProfile cp) != 0)
                {
                    radius = cp.radius_m;
                }

                var cityGo = new GameObject($"City_{CityNames[c]}");
                cityGo.transform.SetParent(_worldRoot);
                cityGo.transform.position = pos;

                // City concrete pad (localPosition so parent position is not doubled)
                var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pad.name = "Pad";
                pad.transform.SetParent(cityGo.transform, false);
                pad.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                pad.transform.localScale = new Vector3(radius, 0.08f, radius);
                pad.GetComponent<Renderer>().sharedMaterial = concreteMat;

                // Simple architectural massing so each city has readable North Indian silhouette
                int blocks = isKarnal ? 10 : 5;
                for (int b = 0; b < blocks; b++)
                {
                    float ang = b * (Mathf.PI * 2f / blocks);
                    float dist = isKarnal ? 18f + (b % 3) * 8f : 12f + (b % 2) * 7f;
                    var bldg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bldg.name = $"Block_{b}";
                    bldg.transform.SetParent(cityGo.transform, false);
                    float h = isKarnal ? 8f + (b % 4) * 4f : 6f + (b % 3) * 5f;
                    bldg.transform.localPosition = new Vector3(Mathf.Cos(ang) * dist, h * 0.5f, Mathf.Sin(ang) * dist);
                    bldg.transform.localScale = new Vector3(6f + (b % 3) * 2f, h, 6f);
                    bldg.GetComponent<Renderer>().sharedMaterial = isKarnal && b == 0 ? ochreMat : (b % 2 == 0 ? sandstoneMat : greenMat);
                }
            }

            if (WorldExportsReady)
            {
                BuildLandmarksFromBlood(sandstoneMat, greenMat);
            }
        }

        private void BuildLandmarksFromBlood(Material sandstoneMat, Material greenMat)
        {
            var lmRoot = new GameObject("NH44_Landmarks").transform;
            lmRoot.SetParent(_worldRoot);
            var dhabaMat = Palette.MakeLitMaterial("M_DhabaAmber", Palette.DhabaAmber, 0.35f);
            var tollMat = Palette.MakeLitMaterial("M_TollSilver", Palette.TollSilver, 0.5f);
            var itMat = Palette.MakeLitMaterial("M_ItGlassBlue", Palette.ItGlassBlue, 0.7f);
            var anomalyMat = Palette.MakeLitMaterial("M_AnomalyViolet", Palette.AnomalyViolet, 0.8f);
            var marketMat = Palette.MakeLitMaterial("M_MarketTerracotta", Palette.MarketTerracotta, 0.25f);

            PolicyState defaultPol;
            Nh44Native.nh44_default_policy(out defaultPol);
            _anomalyCrystals = new Transform[LandmarkCount];
            _anomalyCount = 0;

            for (uint i = 0; i < LandmarkCount; i++)
            {
                if (Nh44Native.nh44_world_get_landmark(i, ref defaultPol, out WorldLandmark lm) == 0) continue;
                string lmName = i < Nh44Native.LandmarkNames.Length ? Nh44Native.LandmarkNames[i] : $"POI_{i}";
                var root = new GameObject($"POI_{lmName}");
                root.transform.SetParent(lmRoot, false);
                root.transform.position = new Vector3(lm.pos_x, 0f, lm.pos_z);

                if (lm.poi_type == 1) // Dhaba pavilion
                {
                    AddPart(root.transform, "Hall", PrimitiveType.Cube, new Vector3(0f, 3f, 0f), new Vector3(12f, 6f, 8f), dhabaMat);
                    AddPart(root.transform, "Canopy", PrimitiveType.Cube, new Vector3(0f, 6.5f, 0f), new Vector3(15f, 0.8f, 11f), marketMat);
                }
                else if (lm.poi_type == 2) // Highway toll plaza gantry
                {
                    AddPart(root.transform, "PillarL", PrimitiveType.Cube, new Vector3(-9.5f, 4.5f, 0f), new Vector3(1.5f, 9f, 2f), tollMat);
                    AddPart(root.transform, "PillarR", PrimitiveType.Cube, new Vector3(9.5f, 4.5f, 0f), new Vector3(1.5f, 9f, 2f), tollMat);
                    AddPart(root.transform, "Beam", PrimitiveType.Cube, new Vector3(0f, 9.2f, 0f), new Vector3(22f, 2.2f, 3.2f), greenMat);
                }
                else if (lm.poi_type == 3) // IT Hub towers
                {
                    AddPart(root.transform, "TowerA", PrimitiveType.Cube, new Vector3(-4f, 14f, 0f), new Vector3(8f, 28f, 8f), itMat);
                    AddPart(root.transform, "TowerB", PrimitiveType.Cube, new Vector3(5f, 10f, 3f), new Vector3(7f, 20f, 7f), tollMat);
                    if (lm.id == KarnalItParkLandmarkId)
                    {
                        _karnalItParkGo = root;
                        root.SetActive(lm.active_flag != 0);
                    }
                }
                else if (lm.poi_type == 4) // Heritage monument
                {
                    AddPart(root.transform, "Plinth", PrimitiveType.Cube, new Vector3(0f, 2f, 0f), new Vector3(14f, 4f, 14f), sandstoneMat);
                    AddPart(root.transform, "Arch", PrimitiveType.Cube, new Vector3(0f, 9f, 0f), new Vector3(8f, 12f, 5f), sandstoneMat);
                    AddPart(root.transform, "Cap", PrimitiveType.Sphere, new Vector3(0f, 16f, 0f), new Vector3(6f, 4f, 6f), dhabaMat);
                }
                else if (lm.poi_type == 7) // Supernatural anomaly monolith
                {
                    AddPart(root.transform, "Ring", PrimitiveType.Cylinder, new Vector3(0f, 0.3f, 0f), new Vector3(14f, 0.3f, 14f), anomalyMat);
                    var crystal = AddPart(root.transform, "Monolith", PrimitiveType.Cube, new Vector3(0f, 12f, 0f), new Vector3(4f, 11f, 4f), anomalyMat);
                    crystal.transform.rotation = Quaternion.Euler(20f, 45f, 15f);
                    _anomalyCrystals[_anomalyCount++] = crystal.transform;
                }
                else // Transit / Market
                {
                    AddPart(root.transform, "Main", PrimitiveType.Cube, new Vector3(0f, 4f, 0f), new Vector3(10f, 8f, 9f), lm.poi_type == 6 ? marketMat : tollMat);
                }
            }
        }

        private static GameObject AddPart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Vector3 CityPos(uint cityId)
        {
            return new Vector3(Nh44Native.nh44_city_coord_x(cityId), 0f, Nh44Native.nh44_city_coord_z(cityId));
        }

        private static void BuildRoadSegment(Transform parent, string name, Vector3 a, Vector3 b, float width, Material mat)
        {
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.name = name;
            seg.transform.SetParent(parent, false);
            Vector3 mid = (a + b) * 0.5f;
            Vector3 diff = b - a;
            seg.transform.position = new Vector3(mid.x, 0.05f, mid.z);
            if (diff.sqrMagnitude > 0.001f)
            {
                seg.transform.rotation = Quaternion.LookRotation(diff.normalized, Vector3.up);
            }
            seg.transform.localScale = new Vector3(width, 0.1f, diff.magnitude);
            seg.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void InitSimulation()
        {
            if (!NativeReady) return;
            Nh44Native.nh44_default_policy(out Policy);
            ResetNeuralOverrides();
            Npcs = new NpcState[npcCount];
            uint created = Nh44Native.nh44_init_npcs(Npcs, (UIntPtr)npcCount, (ulong)DefaultSeed);
            if (created == 0)
            {
                int trap = Nh44Native.blood_last_trap_code();
                NativeError = $"nh44_init_npcs returned 0 (trap code {trap})";
                NativeReady = false;
                Debug.LogError($"[NH44] {NativeError}");
                return;
            }
            Day = 1;
            MinuteOfDay = 495.0f;
            Summary = Nh44Native.nh44_step_npcs(Npcs, (UIntPtr)npcCount, ref Policy, Day, (uint)MinuteOfDay, 0.5f);
            UpdateArjunNeuralState();

            SpawnNpcVisuals();
            ApplyCameraPreset(0);
            Debug.Log($"[NH44] Blood simulation ready: ABI v{AbiVersion}, {npcCount} NPCs, MLP {NeuralParamCount} params ({NeuralWeightsSource}).");
        }

        private void SpawnNpcVisuals()
        {
            if (_npcVisuals != null)
            {
                foreach (var t in _npcVisuals)
                    if (t != null) Destroy(t.gameObject);
            }

            var npcRoot = new GameObject("NH44_NPCs").transform;
            npcRoot.SetParent(_worldRoot);
            var sharedMat = Palette.MakeLitMaterial("M_NpcShared", Palette.AccentOchre, 0.3f);
            if (sharedMat != null) sharedMat.enableInstancing = true;
            var arjunMat = Palette.MakeLitMaterial("M_ArjunGold", Palette.ArjunGold, 0.5f);

            _npcVisuals = new Transform[npcCount];
            _npcRenderers = new Renderer[npcCount];
            _lastActivities = new uint[npcCount];

            for (int i = 0; i < npcCount; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = i == 0 ? "NPC_Arjun_Sharma" : $"NPC_{i}";
                go.transform.SetParent(npcRoot, false);
                // Remove colliders on crowd markers for fast Prototype 0.1 stepping
                Destroy(go.GetComponent<Collider>());
                float s = i == 0 ? 3.2f : 1.7f;
                go.transform.localScale = new Vector3(s, s, s);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = i == 0 ? arjunMat : sharedMat;
                _npcVisuals[i] = go.transform;
                _npcRenderers[i] = r;
                _lastActivities[i] = uint.MaxValue;
            }
            SyncVisuals();
        }

        private void Update()
        {
            if (!NativeReady) return;

            if (!paused && Npcs != null)
            {
                float dtMin = Time.deltaTime * minutesPerSecond;
                MinuteOfDay += dtMin;
                bool crossedMidnight = false;
                if (MinuteOfDay >= MinutesPerDay)
                {
                    MinuteOfDay -= MinutesPerDay;
                    Day += 1;
                    crossedMidnight = true;
                }

                uint stepMinute = (uint)MinuteOfDay;
                _tickSw.Restart();
                if (crossedMidnight && stepMinute != 0)
                {
                    // Ensure midnight financial settlement runs exactly once when crossing 24:00
                    Nh44Native.nh44_step_npcs(Npcs, (UIntPtr)npcCount, ref Policy, Day, 0, 1.0f);
                }
                Summary = Nh44Native.nh44_step_npcs(Npcs, (UIntPtr)npcCount, ref Policy, Day, stepMinute, dtMin);
                _tickSw.Stop();
                LastTickMs = _tickSw.Elapsed.TotalMilliseconds;
                SyncVisuals();
            }

            if (_cameraMode == 2 && _mainCam != null && Npcs != null && Npcs.Length > 0)
            {
                var arjunPos = new Vector3(Npcs[0].pos_x, 0f, Npcs[0].pos_z);
                _mainCam.transform.position = Vector3.Lerp(_mainCam.transform.position, arjunPos + new Vector3(-35f, 38f, -45f), Time.deltaTime * 4f);
                _mainCam.transform.LookAt(arjunPos);
            }

            UpdateArjunNeuralState();
            UpdateWorldAtmosphere();
        }

        private void UpdateWorldAtmosphere()
        {
            if (_anomalyCrystals != null)
            {
                float rot = Time.deltaTime * 28f;
                for (int i = 0; i < _anomalyCount; i++)
                {
                    if (_anomalyCrystals[i] != null)
                        _anomalyCrystals[i].Rotate(0f, rot, 0f);
                }
            }

            if (!WorldExportsReady) return;

            if (Nh44Native.nh44_world_sample_atmosphere(Day, (uint)MinuteOfDay, ref Policy, out WorldAtmosphere atm) != 0)
            {
                Atmosphere = atm;
                float dayT = Mathf.Clamp01((atm.sun_elevation + 0.2f) / 1.2f);
                if (_sunLight != null)
                {
                    float pitch = Mathf.Lerp(-12f, 68f, Mathf.Clamp01(atm.sun_elevation));
                    _sunLight.transform.rotation = Quaternion.Euler(pitch, -30f, 0f);
                    _sunLight.color = atm.sun_elevation < 0.2f
                        ? Color.Lerp(Palette.NightSky, Palette.DawnWarm, dayT)
                        : Color.Lerp(Palette.DawnWarm, Palette.SunWarm, dayT);
                    _sunLight.intensity = Mathf.Lerp(0.3f, 2.0f, dayT);
                }
                RenderSettings.ambientSkyColor = Color.Lerp(Palette.NightSky, Palette.SkyCool, dayT);
                RenderSettings.fog = atm.fog_density > 0.0004f;
                RenderSettings.fogColor = atm.weather_id == 5 ? Palette.AnomalyViolet : Palette.FogMist;
                RenderSettings.fogDensity = atm.fog_density;
            }

            if (Npcs != null && Npcs.Length > 0)
            {
                var a = Npcs[0];
                float d2 = Nh44Native.nh44_world_nearest_landmark(a.pos_x, a.pos_z, ref Policy, out WorldLandmark nearest);
                NearestLandmarkName = nearest.id < Nh44Native.LandmarkNames.Length ? Nh44Native.LandmarkNames[nearest.id] : $"POI {nearest.id}";
                NearestLandmarkDistM = Mathf.Sqrt(Mathf.Max(0f, d2));
            }
        }

        private void UpdateArjunNeuralState()
        {
            if (Npcs == null || Npcs.Length == 0 || _nnWeights == null) return;
            var a = Npcs[0];
            Array.Clear(_nnFeatures, 0, _nnFeatures.Length);

            // Populate semantic inputs matching nh44-sim/neural.blood
            _nnFeatures[0] = Mathf.Clamp01(a.hunger / 100f);                     // hunger
            _nnFeatures[1] = Mathf.Clamp01(1f - a.energy / 100f);               // fatigue
            _nnFeatures[2] = 0.9f;                                               // health
            _nnFeatures[8] = LabThreat >= 0f ? Mathf.Clamp01(LabThreat * 0.95f) : (Policy.recession_active != 0 ? 0.35f : 0.05f);
            _nnFeatures[10] = Mathf.Clamp01(a.happiness / 100f);                // happiness
            _nnFeatures[11] = LabCuriosity >= 0f ? LabCuriosity : 0.5f;         // curiosity
            _nnFeatures[16] = 0.15f;                                             // aggression
            _nnFeatures[17] = 0.65f;                                             // empathy
            _nnFeatures[18] = Mathf.Clamp01(LabCourage);                        // courage
            _nnFeatures[19] = 0.6f;                                              // social_trust
            _nnFeatures[24] = LabThreat >= 0f ? LabThreat : (Policy.recession_active != 0 ? 0.3f : 0.05f);
            _nnFeatures[44] = Mathf.Clamp01((a.monthly_rent_inr * Policy.property_price_mult) / Mathf.Max(1f, a.monthly_salary_inr) + (a.bank_balance_inr < 100000 ? 0.45f : 0.1f));
            _nnFeatures[50] = LabAnomaly >= 0f ? LabAnomaly : 0.05f;            // magic_energy
            _nnFeatures[51] = LabAnomaly >= 0f ? LabAnomaly * 0.3f : 0.0f;      // corruption
            _nnFeatures[58] = a.activity == 2 ? 0.7f : 0.3f;                    // goal_urgency

            if (_mainCam != null)
            {
                ArjunCameraDistance = Vector3.Distance(_mainCam.transform.position, new Vector3(a.pos_x, 0f, a.pos_z));
            }
            ArjunNlodTier = Nh44Native.nh44_nlod_tier(ArjunCameraDistance, LabImportant ? 1u : 0u);

            _nnSw.Restart();
            NeuralActionId = Nh44Native.nh44_neural_infer_single(
                _nnFeatures, (UIntPtr)_nnFeatures.Length,
                _nnWeights, (UIntPtr)_nnWeights.Length,
                _nnH1, (UIntPtr)_nnH1.Length,
                _nnH2, (UIntPtr)_nnH2.Length,
                _nnLogits, (UIntPtr)_nnLogits.Length,
                NeuralProbs, (UIntPtr)NeuralProbs.Length);
            _nnSw.Stop();
            LastNeuralInferUs = _nnSw.Elapsed.TotalMilliseconds * 1000.0;
            NeuralActionProb = NeuralActionId < NeuralProbs.Length ? NeuralProbs[NeuralActionId] : 0f;
        }

        private void SyncVisuals()
        {
            for (int i = 0; i < npcCount; i++)
            {
                var n = Npcs[i];
                _npcVisuals[i].position = new Vector3(n.pos_x, i == 0 ? 3.2f : 1.7f, n.pos_z);
                if (i != 0 && _lastActivities[i] != n.activity)
                {
                    _lastActivities[i] = n.activity;
                    _mpb.SetColor(BaseColorPropId, Palette.ActivityColor(n.activity));
                    _npcRenderers[i].SetPropertyBlock(_mpb);
                }
            }
        }

        public void TogglePause() => paused = !paused;
        public void SetKarnalItPark(bool enabled)
        {
            Policy.karnal_it_park = enabled ? 1u : 0u;
            if (_karnalItParkGo != null) _karnalItParkGo.SetActive(enabled);
        }
        public void SetRecession(bool enabled) => Policy.recession_active = enabled ? 1u : 0u;
        public void SetSpeedMultiplier(float mult) => minutesPerSecond = DefaultMinutesPerSecond * mult;
        public void ResetSim()
        {
            if (_karnalItParkGo != null) _karnalItParkGo.SetActive(false);
            InitSimulation();
        }

        public void SetNeuralPreset(string preset)
        {
            if (preset == "threat")
            {
                LabThreat = 0.95f;
                LabAnomaly = 0.05f;
                LabCuriosity = 0.1f;
                LabCourage = 0.1f;
                LabImportant = true;
                NeuralPresetName = "High Threat";
            }
            else if (preset == "anomaly")
            {
                LabThreat = 0.05f;
                LabAnomaly = 0.90f;
                LabCuriosity = 0.95f;
                LabCourage = 0.65f;
                LabImportant = true;
                NeuralPresetName = "Anomaly Event";
            }
            else
            {
                ResetNeuralOverrides();
            }
            UpdateArjunNeuralState();
        }

        private void ResetNeuralOverrides()
        {
            LabThreat = -1f;
            LabAnomaly = -1f;
            LabCuriosity = -1f;
            LabCourage = 0.45f;
            LabImportant = false;
            NeuralPresetName = "Live State";
        }

        public void ApplyCameraPreset(int mode)
        {
            _cameraMode = mode;
            if (_mainCam == null) return;
            if (mode == 0)
            {
                _mainCam.transform.position = new Vector3(-85f, 72f, 650f);
                _mainCam.transform.LookAt(new Vector3(0f, 0f, 760f));
            }
            else if (mode == 1)
            {
                _mainCam.transform.position = new Vector3(-420f, 680f, 220f);
                _mainCam.transform.LookAt(new Vector3(0f, 0f, 730f));
            }
        }

        private void OnDestroy()
        {
            if (_bloodEntered)
            {
                try
                {
                    Nh44Native.blood_thread_leave();
                }
                catch (Exception)
                {
                    // Ignore teardown errors if the plugin failed to load
                }
                _bloodEntered = false;
            }
        }
    }
}
