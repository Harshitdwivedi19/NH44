using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;

namespace NH44
{
    /// <summary>
    /// Prototype 0.1 cinematic host driving the Delhi-Chandigarh NH-44 living world,
    /// autonomous NPC traffic, procedural PBR architecture, landmarks, atmosphere,
    /// and hybrid neural MLP + NLOD inference directly from Blood (libnh44_sim / nh44_sim.dll).
    /// </summary>
    public class Nh44WorldController : MonoBehaviour
    {
        public static readonly string[] CityNames =
        {
            "Vayantara", "Arvex District", "Solis Sector",
            "Meruvan South", "Meruvan Crossing", "Dharvanta",
            "Keshvara", "Tirthavara", "Narthaka Junction",
            "Avarnagar", "Avarnagar West", "Velmora"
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
        public float MinuteOfDay { get; private set; } = 995.0f; // 16:35 golden-hour start
        public double LastTickMs { get; private set; }
        public double LastNeuralInferUs { get; private set; }
        public uint AbiVersion { get; private set; }
        public bool IsPaused => paused;
        public bool NativeReady { get; private set; }
        public string NativeError { get; private set; }
        public int CameraMode => _cameraMode;
        public float SpeedMultiplier { get; private set; } = 1.0f;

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
        private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

        private readonly Stopwatch _tickSw = new Stopwatch();
        private readonly Stopwatch _nnSw = new Stopwatch();

        private float[] _nnWeights;
        private float[] _nnFeatures;
        private float[] _nnH1;
        private float[] _nnH2;
        private float[] _nnLogits;
        private Transform[] _npcVisuals;
        private Renderer[] _npcBodyRenderers;
        private uint[] _lastActivities;
        private GameObject _karnalItParkGo;
        private Transform[] _anomalyCrystals;
        private Transform[] _anomalyShards;
        private Light[] _anomalyLights;
        private int _anomalyCount;
        private Light _sunLight;
        private Material _facadeWarmMat;
        private Material _facadeStoneMat;
        private Material _facadeSageMat;
        private Material _facadeBrickMat;
        private Material _glassTowerMat;
        private Material _streetLampBulbMat;
        private Material _headlightMat;
        private Material _taillightMat;
        private Material _anomalyCoreMat;
        private Material _dhabaSignMat;
        private MaterialPropertyBlock _mpb;
        private bool _bloodEntered;
        private bool _nightActive;
        private Transform _worldRoot;
        private Camera _mainCam;
        private int _cameraMode; // 0=Karnal hero, 1=Highway, 2=Full NH-44, 3=Follow Arjun, -1=Free fly
        private float _camYaw;
        private float _camPitch;

        private void Awake()
        {
            npcCount = Math.Max(1, npcCount);
            _mpb = new MaterialPropertyBlock();
            _mainCam = Camera.main;
            if (_mainCam != null)
            {
                if (_mainCam.farClipPlane < 4000f) _mainCam.farClipPlane = 4000f;
                _mainCam.fieldOfView = 52f;
                _mainCam.clearFlags = CameraClearFlags.SolidColor;
                _mainCam.backgroundColor = Palette.HorizonHaze;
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
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Palette.HorizonHaze;
            RenderSettings.fogDensity = 0.00075f;

            var sun = FindAnyObjectByType<Light>();
            if (sun != null && sun.type == LightType.Directional)
            {
                _sunLight = sun;
                sun.color = Palette.SunWarm;
                sun.shadows = LightShadows.Soft;
                sun.intensity = 2.1f;
            }
        }

        private void BuildEnvironment()
        {
            _worldRoot = new GameObject("NH44_World").transform;

            // Procedural PBR materials (zero external assets)
            var farmlandMat = Palette.MakeFarmlandMaterial(16f, 26f);
            var cityGridMat = Palette.MakeCityGridMaterial();
            var concreteMat = Palette.MakeLitMaterial("M_Concrete", Palette.Concrete, 0.16f);
            var concreteLightMat = Palette.MakeLitMaterial("M_ConcreteLight", Palette.ConcreteLight, 0.18f);
            var steelMat = Palette.MakeLitMaterial("M_Steel", Palette.TollSilver, 0.55f, 0.65f);
            var greenSignMat = Palette.MakeLitMaterial("M_HighwayGreen", Palette.HighwayGreen, 0.28f);
            var barkMat = Palette.MakeLitMaterial("M_Bark", Palette.BarkBrown, 0.08f);
            var neemMat = Palette.MakeFoliageMaterial("M_FoliageNeem", Palette.FoliageNeem);
            var eucMat = Palette.MakeFoliageMaterial("M_FoliageEuc", Palette.FoliageEucalyptus);
            var foothillMat = Palette.MakeLitMaterial("M_Foothills", Palette.FoothillSlate, 0.06f);
            var obsidianMat = Palette.MakeLitMaterial("M_Obsidian", Palette.Hex("#1A1625"), 0.72f, 0.45f);

            Palette.MakeFacadeMaterial("M_FacadeWarm", Palette.Sandstone, false, out _facadeWarmMat);
            Palette.MakeFacadeMaterial("M_FacadeStone", Palette.Limestone, false, out _facadeStoneMat);
            Palette.MakeFacadeMaterial("M_FacadeSage", Palette.SagePlaster, false, out _facadeSageMat);
            Palette.MakeFacadeMaterial("M_FacadeBrick", Palette.BrickTerracotta, false, out _facadeBrickMat);
            Palette.MakeFacadeMaterial("M_GlassTower", Palette.ItGlassBlue, true, out _glassTowerMat);
            _streetLampBulbMat = Palette.MakeEmissiveMaterial("M_StreetLamp", Palette.Hex("#FDE68A"), Palette.Hex("#FFD180"), 0.2f);
            _dhabaSignMat = Palette.MakeEmissiveMaterial("M_DhabaSign", Palette.DhabaAmber, Palette.Hex("#FF9E3D"), 0.8f);
            _headlightMat = Palette.MakeEmissiveMaterial("M_Headlight", Color.white, Palette.Hex("#FFF3D1"), 0.5f);
            _taillightMat = Palette.MakeEmissiveMaterial("M_Taillight", Palette.Hex("#C53030"), Palette.Hex("#FF3B30"), 0.4f);
            _anomalyCoreMat = Palette.MakeEmissiveMaterial("M_AnomalyCore", Palette.AnomalyViolet, Palette.AnomalyGlow, 2.8f, 0.85f);

            // Expansive Haryana / Delhi-Chandigarh agricultural patchwork plains
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "CorridorGround";
            ground.transform.SetParent(_worldRoot);
            ground.transform.position = new Vector3(0f, 0f, 750f);
            ground.transform.localScale = new Vector3(260f, 1f, 360f);
            Destroy(ground.GetComponent<Collider>());
            ground.GetComponent<Renderer>().sharedMaterial = farmlandMat;

            // Shivalik foothills rising along the northern horizon behind Tricity
            BuildShivalikFoothills(_worldRoot, foothillMat);

            // Road network from Blood RoadEdge graph
            BuildRoadNetwork(concreteLightMat, steelMat, greenSignMat, barkMat, neemMat, eucMat);

            // 12 realistic North Indian city districts
            Material[] facadeMats = { _facadeWarmMat, _facadeStoneMat, _facadeSageMat, _facadeBrickMat };
            for (uint c = 0; c < CityNames.Length; c++)
            {
                Vector3 pos = CityPos(c);
                bool isKarnal = c == KarnalCityId;
                float radius = isKarnal ? 72f : 44f;
                if (WorldExportsReady && Nh44Native.nh44_world_get_city(c, out CityProfile cp) != 0)
                {
                    radius = cp.radius_m;
                }
                BuildCityDistrict(_worldRoot, FictionalNamingRegistry.GetCityName(c), pos, radius, isKarnal, c, cityGridMat, concreteMat, concreteLightMat, facadeMats, neemMat, barkMat);
            }

            // 30 grounded hero landmarks from Blood
            if (WorldExportsReady)
            {
                BuildLandmarksFromBlood(concreteMat, concreteLightMat, steelMat, greenSignMat, obsidianMat);
            }
        }

        private void BuildShivalikFoothills(Transform parent, Material mat)
        {
            var ridgeRoot = new GameObject("Shivalik_Foothills").transform;
            ridgeRoot.SetParent(parent, false);
            for (int i = 0; i < 16; i++)
            {
                float x = -1100f + i * 155f + ((i % 3) - 1) * 40f;
                float z = 1920f + (i % 4) * 140f;
                float h = 110f + (i % 5) * 38f;
                float w = 340f + (i % 3) * 90f;
                var mound = AddPart(ridgeRoot, $"Ridge_{i}", PrimitiveType.Sphere, new Vector3(x, -h * 0.28f, z), new Vector3(w, h * 1.1f, 260f + (i % 3) * 70f), mat);
                mound.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void BuildRoadNetwork(Material medianMat, Material steelMat, Material signMat, Material barkMat, Material neemMat, Material eucMat)
        {
            var roadRoot = new GameObject("NH44_Roads").transform;
            roadRoot.SetParent(_worldRoot, false);
            var propRoot = new GameObject("NH44_HighwayProps").transform;
            propRoot.SetParent(_worldRoot, false);

            if (WorldExportsReady)
            {
                for (uint r = 0; r < RoadCount; r++)
                {
                    if (Nh44Native.nh44_world_get_road(r, out RoadEdge edge) == 0) continue;
                    Vector3 a = CityPos(edge.from_city);
                    Vector3 b = CityPos(edge.to_city);
                    float width = Math.Max(10f, edge.lanes * 2.4f);
                    float dist = Vector3.Distance(a, b);
                    bool isSpine = edge.road_type == 0;
                    var roadMat = Palette.MakeHighwayMaterial($"M_Road_{edge.from_city}_{edge.to_city}", dist / 28f, isSpine);
                    BuildRoadSegment(roadRoot, $"Road_{edge.from_city}_{edge.to_city}", a, b, width, roadMat, medianMat, isSpine);

                    if (isSpine)
                    {
                        PopulateHighwayCorridorProps(propRoot, a, b, width, medianMat, steelMat, signMat, barkMat, neemMat, eucMat);
                    }
                }
            }
            else
            {
                var spineMat = Palette.MakeHighwayMaterial("M_Spine", 52f, true);
                Vector3 a = new Vector3(0f, 0f, 0f);
                Vector3 b = new Vector3(0f, 0f, 1480f);
                BuildRoadSegment(roadRoot, "NH44_Highway", a, b, 19f, spineMat, medianMat, true);
                PopulateHighwayCorridorProps(propRoot, a, b, 19f, medianMat, steelMat, signMat, barkMat, neemMat, eucMat);
            }
        }

        private void PopulateHighwayCorridorProps(
            Transform parent, Vector3 a, Vector3 b, float width,
            Material concreteMat, Material steelMat, Material signMat, Material barkMat, Material neemMat, Material eucMat)
        {
            Vector3 diff = b - a;
            float len = diff.magnitude;
            if (len < 10f) return;
            Vector3 dir = diff / len;
            Vector3 right = new Vector3(dir.z, 0f, -dir.x);
            float treeOffset = width * 0.5f + 5.5f;
            float lampOffset = width * 0.5f + 1.2f;

            int steps = Math.Max(2, (int)(len / 36f));
            for (int i = 1; i < steps; i++)
            {
                float t = i / (float)steps;
                Vector3 center = a + diff * t;

                // Alternating neem / eucalyptus avenue trees on both highway shoulders
                Material leafMat = (i % 2 == 0) ? neemMat : eucMat;
                float scale = 0.85f + ((i * 37) % 10) * 0.045f;
                BuildTree(parent, center - right * treeOffset, scale, barkMat, leafMat);
                BuildTree(parent, center + right * treeOffset, scale * 0.94f, barkMat, (i % 2 == 0) ? eucMat : neemMat);

                // Tall highway LED streetlights every ~72m
                if (i % 2 == 0)
                {
                    float side = (i % 4 == 0) ? -1f : 1f;
                    BuildStreetLamp(parent, center + right * (lampOffset * side), dir, side, steelMat);
                }

                // Occasional green NH-44 overhead highway directional sign
                if (i == steps / 2 && len > 160f)
                {
                    BuildOverheadSign(parent, center, dir, width + 3f, steelMat, signMat);
                }
            }
        }

        private void BuildTree(Transform parent, Vector3 pos, float scale, Material barkMat, Material leafMat)
        {
            var tGo = new GameObject("Tree");
            tGo.transform.SetParent(parent, false);
            tGo.transform.position = pos;
            AddPart(tGo.transform, "Trunk", PrimitiveType.Cylinder, new Vector3(0f, 2.2f * scale, 0f), new Vector3(0.55f * scale, 2.2f * scale, 0.55f * scale), barkMat);
            AddPart(tGo.transform, "CanopyA", PrimitiveType.Sphere, new Vector3(0f, 5.2f * scale, 0f), new Vector3(4.6f * scale, 3.6f * scale, 4.6f * scale), leafMat);
            AddPart(tGo.transform, "CanopyB", PrimitiveType.Sphere, new Vector3(1.1f * scale, 4.4f * scale, 0.6f * scale), new Vector3(3.1f * scale, 2.6f * scale, 3.1f * scale), leafMat);
        }

        private void BuildStreetLamp(Transform parent, Vector3 pos, Vector3 roadDir, float side, Material steelMat)
        {
            var lamp = new GameObject("StreetLamp");
            lamp.transform.SetParent(parent, false);
            lamp.transform.position = pos;
            lamp.transform.rotation = Quaternion.LookRotation(roadDir, Vector3.up);
            AddPart(lamp.transform, "Pole", PrimitiveType.Cylinder, new Vector3(0f, 4.5f, 0f), new Vector3(0.22f, 4.5f, 0.22f), steelMat);
            AddPart(lamp.transform, "Arm", PrimitiveType.Cube, new Vector3(-side * 1.1f, 8.9f, 0f), new Vector3(2.4f, 0.16f, 0.22f), steelMat);
            var bulb = AddPart(lamp.transform, "Bulb", PrimitiveType.Cube, new Vector3(-side * 2.1f, 8.75f, 0f), new Vector3(0.9f, 0.16f, 0.45f), _streetLampBulbMat);
            bulb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void BuildOverheadSign(Transform parent, Vector3 pos, Vector3 roadDir, float span, Material steelMat, Material signMat)
        {
            var gantry = new GameObject("HighwaySign");
            gantry.transform.SetParent(parent, false);
            gantry.transform.position = pos;
            gantry.transform.rotation = Quaternion.LookRotation(roadDir, Vector3.up);
            float half = span * 0.5f;
            AddPart(gantry.transform, "PostL", PrimitiveType.Cylinder, new Vector3(-half, 4.2f, 0f), new Vector3(0.35f, 4.2f, 0.35f), steelMat);
            AddPart(gantry.transform, "PostR", PrimitiveType.Cylinder, new Vector3(half, 4.2f, 0f), new Vector3(0.35f, 4.2f, 0.35f), steelMat);
            AddPart(gantry.transform, "Beam", PrimitiveType.Cube, new Vector3(0f, 8.2f, 0f), new Vector3(span + 0.6f, 0.38f, 0.38f), steelMat);
            AddPart(gantry.transform, "Board", PrimitiveType.Cube, new Vector3(0f, 7.6f, 0.3f), new Vector3(span * 0.62f, 2.1f, 0.22f), signMat);
        }

        private void BuildCityDistrict(
            Transform parent, string cityName, Vector3 pos, float radius, bool isKarnal, uint cityId,
            Material cityGridMat, Material concreteMat, Material lightMat, Material[] facadeMats, Material leafMat, Material barkMat)
        {
            var cityGo = new GameObject($"City_{cityName}");
            cityGo.transform.SetParent(parent, false);
            cityGo.transform.position = pos;

            // Grounded paved urban sector grid pad (replaces flat beige disc)
            float padSide = radius * 1.45f;
            var pad = AddPart(cityGo.transform, "SectorGrid", PrimitiveType.Cube, new Vector3(0f, 0.04f, 0f), new Vector3(padSide, 0.08f, padSide), cityGridMat);
            pad.GetComponent<Renderer>().receiveShadows = true;

            // Perimeter avenue trees around the district
            int parkTrees = isKarnal ? 10 : 6;
            for (int t = 0; t < parkTrees; t++)
            {
                float ang = t * (Mathf.PI * 2f / parkTrees) + 0.35f;
                float d = padSide * 0.46f;
                BuildTree(cityGo.transform, new Vector3(pos.x + Mathf.Cos(ang) * d, 0f, pos.z + Mathf.Sin(ang) * d), 0.9f, barkMat, leafMat);
            }

            // Multi-part North Indian architecture (plinth + textured facade + parapet + rooftop tank)
            int blocks = isKarnal ? 16 : 9;
            for (int b = 0; b < blocks; b++)
            {
                float ang = b * (Mathf.PI * 2f / blocks) + cityId * 0.4f;
                float dist = isKarnal ? 14f + (b % 4) * 10.5f : 11f + (b % 3) * 8f;
                float bx = Mathf.Cos(ang) * dist;
                float bz = Mathf.Sin(ang) * dist;
                // Keep central NH-44 spine lane clear of buildings
                if (Mathf.Abs(pos.x + bx) < 15.5f && cityId >= 3 && cityId <= 9) continue;

                float bw = 6.5f + ((b * 7 + (int)cityId) % 4) * 2.1f;
                float bd = 6.0f + ((b * 3 + (int)cityId) % 3) * 2.0f;
                float bh = isKarnal ? 8f + (b % 5) * 3.8f : 7f + (b % 4) * 4.2f;
                Material fMat = facadeMats[(b + (int)cityId) % facadeMats.Length];

                var bGo = new GameObject($"Bldg_{b}");
                bGo.transform.SetParent(cityGo.transform, false);
                bGo.transform.localPosition = new Vector3(bx, 0f, bz);
                bGo.transform.localRotation = Quaternion.Euler(0f, (b % 4) * 90f, 0f);

                // Ground plinth
                AddPart(bGo.transform, "Plinth", PrimitiveType.Cube, new Vector3(0f, 0.45f, 0f), new Vector3(bw + 0.6f, 0.9f, bd + 0.6f), concreteMat);
                // Main textured facade volume
                AddPart(bGo.transform, "Body", PrimitiveType.Cube, new Vector3(0f, 0.9f + bh * 0.5f, 0f), new Vector3(bw, bh, bd), fMat);
                // Roof parapet rim
                AddPart(bGo.transform, "Parapet", PrimitiveType.Cube, new Vector3(0f, 0.9f + bh + 0.35f, 0f), new Vector3(bw + 0.45f, 0.7f, bd + 0.45f), lightMat);
                // Rooftop stairwell / overhead concrete water tank (iconic North Indian skyline detail)
                if (b % 2 == 0)
                {
                    AddPart(bGo.transform, "Tank", PrimitiveType.Cylinder, new Vector3(bw * 0.22f, 0.9f + bh + 1.35f, bd * 0.2f), new Vector3(1.1f, 0.8f, 1.1f), lightMat);
                }
            }
        }

        private void BuildLandmarksFromBlood(Material concreteMat, Material lightMat, Material steelMat, Material signMat, Material obsidianMat)
        {
            var lmRoot = new GameObject("NH44_Landmarks").transform;
            lmRoot.SetParent(_worldRoot, false);
            var dhabaRoofMat = Palette.MakeLitMaterial("M_DhabaRoof", Palette.BrickTerracotta, 0.22f);
            var sandstoneMat = _facadeWarmMat;
            var marketMat = _facadeBrickMat;
            var beaconMat = Palette.MakeEmissiveMaterial("M_Beacon", Palette.Hex("#EF4444"), Palette.Hex("#FF4444"), 2.2f);

            PolicyState defaultPol;
            Nh44Native.nh44_default_policy(out defaultPol);
            _anomalyCrystals = new Transform[LandmarkCount];
            _anomalyShards = new Transform[LandmarkCount * 3];
            _anomalyLights = new Light[LandmarkCount];
            _anomalyCount = 0;

            for (uint i = 0; i < LandmarkCount; i++)
            {
                if (Nh44Native.nh44_world_get_landmark(i, ref defaultPol, out WorldLandmark lm) == 0) continue;
                string lmName = i < Nh44Native.LandmarkNames.Length ? Nh44Native.LandmarkNames[i] : $"POI_{i}";
                var root = new GameObject($"POI_{lmName}");
                root.transform.SetParent(lmRoot, false);
                root.transform.position = new Vector3(lm.pos_x, 0f, lm.pos_z);

                if (lm.poi_type == 1) // North Indian Highway Dhaba
                {
                    AddPart(root.transform, "Apron", PrimitiveType.Cube, new Vector3(0f, 0.08f, 0f), new Vector3(22f, 0.16f, 16f), concreteMat);
                    AddPart(root.transform, "Hall", PrimitiveType.Cube, new Vector3(0f, 3.0f, 0f), new Vector3(14f, 6f, 9f), _facadeStoneMat);
                    AddPart(root.transform, "Canopy", PrimitiveType.Cube, new Vector3(0f, 6.2f, 0f), new Vector3(18f, 0.6f, 13f), dhabaRoofMat);
                    AddPart(root.transform, "Fascia", PrimitiveType.Cube, new Vector3(0f, 7.0f, -6.4f), new Vector3(12f, 1.3f, 0.35f), _dhabaSignMat);
                    var pLight = new GameObject("DhabaGlow").AddComponent<Light>();
                    pLight.transform.SetParent(root.transform, false);
                    pLight.transform.localPosition = new Vector3(0f, 5.2f, -4.5f);
                    pLight.type = LightType.Point;
                    pLight.color = Palette.Hex("#FFB35C");
                    pLight.range = 24f;
                    pLight.intensity = 1.6f;
                }
                else if (lm.poi_type == 2) // Highway Toll Plaza Gantry
                {
                    AddPart(root.transform, "Slab", PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(26f, 0.24f, 12f), concreteMat);
                    for (int lane = -1; lane <= 1; lane++)
                    {
                        float lx = lane * 7.5f;
                        AddPart(root.transform, $"Island_{lane}", PrimitiveType.Cube, new Vector3(lx, 0.6f, 0f), new Vector3(1.8f, 1.2f, 9f), lightMat);
                        AddPart(root.transform, $"Booth_{lane}", PrimitiveType.Cube, new Vector3(lx, 2.2f, 0f), new Vector3(2.0f, 3.0f, 2.6f), steelMat);
                    }
                    AddPart(root.transform, "PillarL", PrimitiveType.Cube, new Vector3(-12.5f, 5.0f, 0f), new Vector3(1.4f, 10f, 2.2f), steelMat);
                    AddPart(root.transform, "PillarR", PrimitiveType.Cube, new Vector3(12.5f, 5.0f, 0f), new Vector3(1.4f, 10f, 2.2f), steelMat);
                    AddPart(root.transform, "Truss", PrimitiveType.Cube, new Vector3(0f, 9.6f, 0f), new Vector3(27f, 1.6f, 4.2f), steelMat);
                    AddPart(root.transform, "Fascia", PrimitiveType.Cube, new Vector3(0f, 9.7f, -2.2f), new Vector3(24f, 1.8f, 0.25f), signMat);
                    AddPart(root.transform, "Beacon", PrimitiveType.Sphere, new Vector3(0f, 10.9f, 0f), new Vector3(0.8f, 0.8f, 0.8f), beaconMat);
                }
                else if (lm.poi_type == 3) // Glass Curtain-Wall IT Hub Twin Towers
                {
                    AddPart(root.transform, "Podium", PrimitiveType.Cube, new Vector3(0f, 1.8f, 0f), new Vector3(24f, 3.6f, 18f), concreteMat);
                    AddPart(root.transform, "TowerA", PrimitiveType.Cube, new Vector3(-5.2f, 18.0f, 0f), new Vector3(9.5f, 32f, 9.5f), _glassTowerMat);
                    AddPart(root.transform, "CrownA", PrimitiveType.Cube, new Vector3(-5.2f, 35.0f, 0f), new Vector3(7.2f, 2.6f, 7.2f), steelMat);
                    AddPart(root.transform, "TowerB", PrimitiveType.Cube, new Vector3(5.8f, 13.5f, 2.2f), new Vector3(8.5f, 23f, 8.5f), _glassTowerMat);
                    AddPart(root.transform, "RoofFin", PrimitiveType.Cube, new Vector3(5.8f, 25.8f, 2.2f), new Vector3(8.8f, 1.8f, 0.8f), steelMat);
                    AddPart(root.transform, "AviBeacon", PrimitiveType.Sphere, new Vector3(-5.2f, 36.8f, 0f), new Vector3(0.8f, 0.8f, 0.8f), beaconMat);
                    if (lm.id == KarnalItParkLandmarkId)
                    {
                        _karnalItParkGo = root;
                        root.SetActive(lm.active_flag != 0);
                    }
                }
                else if (lm.poi_type == 4) // Stepped Sandstone Heritage Monument
                {
                    AddPart(root.transform, "Plinth", PrimitiveType.Cube, new Vector3(0f, 1.2f, 0f), new Vector3(18f, 2.4f, 18f), concreteMat);
                    AddPart(root.transform, "PierL", PrimitiveType.Cube, new Vector3(-4.2f, 8.4f, 0f), new Vector3(3.4f, 12f, 5.4f), sandstoneMat);
                    AddPart(root.transform, "PierR", PrimitiveType.Cube, new Vector3(4.2f, 8.4f, 0f), new Vector3(3.4f, 12f, 5.4f), sandstoneMat);
                    AddPart(root.transform, "Lintel", PrimitiveType.Cube, new Vector3(0f, 15.6f, 0f), new Vector3(12.2f, 3.2f, 5.8f), sandstoneMat);
                    AddPart(root.transform, "Cornice", PrimitiveType.Cube, new Vector3(0f, 17.6f, 0f), new Vector3(13.2f, 0.9f, 6.6f), lightMat);
                    AddPart(root.transform, "Dome", PrimitiveType.Sphere, new Vector3(0f, 19.2f, 0f), new Vector3(5.5f, 3.6f, 5.5f), lightMat);
                }
                else if (lm.poi_type == 7) // Cinematic Obsidian Supernatural Anomaly
                {
                    AddPart(root.transform, "BaseRing", PrimitiveType.Cylinder, new Vector3(0f, 0.35f, 0f), new Vector3(16f, 0.35f, 16f), obsidianMat);
                    AddPart(root.transform, "CoreDisc", PrimitiveType.Cylinder, new Vector3(0f, 0.45f, 0f), new Vector3(8.5f, 0.25f, 8.5f), _anomalyCoreMat);
                    var crystal = AddPart(root.transform, "Monolith", PrimitiveType.Cube, new Vector3(0f, 12.5f, 0f), new Vector3(3.2f, 12.5f, 3.2f), _anomalyCoreMat);
                    crystal.transform.rotation = Quaternion.Euler(14f, 45f, 10f);
                    _anomalyCrystals[_anomalyCount] = crystal.transform;
                    for (int s = 0; s < 3; s++)
                    {
                        float ang = s * (Mathf.PI * 2f / 3f);
                        var shard = AddPart(root.transform, $"Shard_{s}", PrimitiveType.Cube, new Vector3(Mathf.Cos(ang) * 7f, 8f + s * 2.5f, Mathf.Sin(ang) * 7f), new Vector3(1.1f, 3.2f, 1.1f), obsidianMat);
                        _anomalyShards[_anomalyCount * 3 + s] = shard.transform;
                    }
                    var aLight = new GameObject("AnomalyLight").AddComponent<Light>();
                    aLight.transform.SetParent(root.transform, false);
                    aLight.transform.localPosition = new Vector3(0f, 10f, 0f);
                    aLight.type = LightType.Point;
                    aLight.color = Palette.AnomalyGlow;
                    aLight.range = 42f;
                    aLight.intensity = 2.6f;
                    _anomalyLights[_anomalyCount] = aLight;
                    _anomalyCount++;
                }
                else // Transit hub / Sector market
                {
                    AddPart(root.transform, "Base", PrimitiveType.Cube, new Vector3(0f, 0.2f, 0f), new Vector3(16f, 0.4f, 14f), concreteMat);
                    AddPart(root.transform, "Main", PrimitiveType.Cube, new Vector3(0f, 4.0f, 0f), new Vector3(12f, 7.6f, 9f), lm.poi_type == 6 ? marketMat : steelMat);
                    AddPart(root.transform, "Canopy", PrimitiveType.Cube, new Vector3(0f, 8.2f, 0f), new Vector3(14f, 0.7f, 11f), lightMat);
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

        private static void BuildRoadSegment(Transform parent, string name, Vector3 a, Vector3 b, float width, Material mat, Material medianMat, bool addMedian)
        {
            Vector3 mid = (a + b) * 0.5f;
            Vector3 diff = b - a;
            float len = diff.magnitude;
            Quaternion rot = diff.sqrMagnitude > 0.001f ? Quaternion.LookRotation(diff.normalized, Vector3.up) : Quaternion.identity;

            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.name = name;
            seg.transform.SetParent(parent, false);
            seg.transform.position = new Vector3(mid.x, 0.06f, mid.z);
            seg.transform.rotation = rot;
            seg.transform.localScale = new Vector3(width, 0.12f, len);
            Destroy(seg.GetComponent<Collider>());
            seg.GetComponent<Renderer>().sharedMaterial = mat;

            if (addMedian && len > 20f)
            {
                var curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                curb.name = name + "_Median";
                curb.transform.SetParent(parent, false);
                curb.transform.position = new Vector3(mid.x, 0.32f, mid.z);
                curb.transform.rotation = rot;
                curb.transform.localScale = new Vector3(0.75f, 0.48f, len);
                Destroy(curb.GetComponent<Collider>());
                curb.GetComponent<Renderer>().sharedMaterial = medianMat;
            }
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
            MinuteOfDay = 995.0f; // 16:35 golden-hour hero lighting
            Summary = Nh44Native.nh44_step_npcs(Npcs, (UIntPtr)npcCount, ref Policy, Day, (uint)MinuteOfDay, 0.5f);
            UpdateArjunNeuralState();
            UpdateWorldAtmosphere();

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
            npcRoot.SetParent(_worldRoot, false);
            var sharedBodyMat = Palette.MakeLitMaterial("M_NpcBody", Palette.ConcreteLight, 0.45f, 0.25f);
            if (sharedBodyMat != null) sharedBodyMat.enableInstancing = true;
            var arjunMat = Palette.MakeEmissiveMaterial("M_ArjunHero", Palette.ArjunGold, Palette.ArjunGold, 0.35f, 0.72f);
            var cabinMat = Palette.MakeLitMaterial("M_CarCabin", Palette.Hex("#1E293B"), 0.85f, 0.3f);

            _npcVisuals = new Transform[npcCount];
            _npcBodyRenderers = new Renderer[npcCount];
            _lastActivities = new uint[npcCount];

            for (int i = 0; i < npcCount; i++)
            {
                bool isArjun = i == 0;
                bool isCar = isArjun || Npcs[i].owns_car != 0;
                var go = new GameObject(isArjun ? $"Hero_{FictionalNamingRegistry.ProtagonistName.Replace(' ', '_')}" : (isCar ? $"Car_{i}" : $"Ped_{i}"));
                go.transform.SetParent(npcRoot, false);

                if (isCar)
                {
                    float s = isArjun ? 1.45f : 1.0f;
                    var body = AddPart(go.transform, "Chassis", PrimitiveType.Cube, new Vector3(0f, 0.75f * s, 0f), new Vector3(1.9f * s, 0.85f * s, 4.1f * s), isArjun ? arjunMat : sharedBodyMat);
                    AddPart(go.transform, "Cabin", PrimitiveType.Cube, new Vector3(0f, 1.45f * s, -0.25f * s), new Vector3(1.65f * s, 0.65f * s, 2.2f * s), cabinMat);
                    AddPart(go.transform, "HeadL", PrimitiveType.Cube, new Vector3(-0.6f * s, 0.75f * s, 2.08f * s), new Vector3(0.45f * s, 0.24f * s, 0.1f * s), _headlightMat);
                    AddPart(go.transform, "HeadR", PrimitiveType.Cube, new Vector3(0.6f * s, 0.75f * s, 2.08f * s), new Vector3(0.45f * s, 0.24f * s, 0.1f * s), _headlightMat);
                    AddPart(go.transform, "TailL", PrimitiveType.Cube, new Vector3(-0.6f * s, 0.78f * s, -2.08f * s), new Vector3(0.48f * s, 0.2f * s, 0.1f * s), _taillightMat);
                    AddPart(go.transform, "TailR", PrimitiveType.Cube, new Vector3(0.6f * s, 0.78f * s, -2.08f * s), new Vector3(0.48f * s, 0.2f * s, 0.1f * s), _taillightMat);
                    if (isArjun)
                    {
                        AddPart(go.transform, "Marker", PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(6.5f, 0.06f, 6.5f), arjunMat);
                    }
                    _npcBodyRenderers[i] = body.GetComponent<Renderer>();
                }
                else
                {
                    var torso = AddPart(go.transform, "Torso", PrimitiveType.Capsule, new Vector3(0f, 1.0f, 0f), new Vector3(0.85f, 1.0f, 0.85f), sharedBodyMat);
                    AddPart(go.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 2.15f, 0f), new Vector3(0.62f, 0.62f, 0.62f), _facadeWarmMat);
                    _npcBodyRenderers[i] = torso.GetComponent<Renderer>();
                }

                _npcVisuals[i] = go.transform;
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
                    Nh44Native.nh44_step_npcs(Npcs, (UIntPtr)npcCount, ref Policy, Day, 0, 1.0f);
                }
                Summary = Nh44Native.nh44_step_npcs(Npcs, (UIntPtr)npcCount, ref Policy, Day, stepMinute, dtMin);
                _tickSw.Stop();
                LastTickMs = _tickSw.Elapsed.TotalMilliseconds;
                SyncVisuals();
            }

            HandleCameraInput();

            if (_cameraMode == 3 && _mainCam != null && Npcs != null && Npcs.Length > 0)
            {
                var arjunPos = new Vector3(Npcs[0].pos_x, 0f, Npcs[0].pos_z);
                _mainCam.transform.position = Vector3.Lerp(_mainCam.transform.position, arjunPos + new Vector3(-22f, 18f, -34f), Time.deltaTime * 4f);
                _mainCam.transform.LookAt(arjunPos + Vector3.up * 2f);
            }

            UpdateArjunNeuralState();
            UpdateWorldAtmosphere();
        }

        private void HandleCameraInput()
        {
            if (_mainCam == null) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    _cameraMode = -1;
                    Vector2 delta = mouse.delta.ReadValue();
                    _camYaw += delta.x * 0.16f;
                    _camPitch = Mathf.Clamp(_camPitch - delta.y * 0.14f, -45f, 82f);
                    _mainCam.transform.rotation = Quaternion.Euler(_camPitch, _camYaw, 0f);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    _cameraMode = -1;
                    _mainCam.transform.position += _mainCam.transform.forward * (scroll * 0.14f);
                }
            }

            if (kb != null)
            {
                Vector3 move = Vector3.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move += _mainCam.transform.forward;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move -= _mainCam.transform.forward;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move += _mainCam.transform.right;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move -= _mainCam.transform.right;
                if (kb.eKey.isPressed) move += Vector3.up;
                if (kb.qKey.isPressed) move -= Vector3.up;

                if (move.sqrMagnitude > 0.001f)
                {
                    _cameraMode = -1;
                    float spd = kb.leftShiftKey.isPressed ? 220f : 75f;
                    Vector3 next = _mainCam.transform.position + move.normalized * (spd * Time.deltaTime);
                    next.y = Mathf.Max(3f, next.y);
                    _mainCam.transform.position = next;
                }
            }
        }

        private void UpdateWorldAtmosphere()
        {
            if (_anomalyCrystals != null)
            {
                float t = Time.unscaledTime;
                float rot = Time.deltaTime * 34f;
                for (int i = 0; i < _anomalyCount && i < _anomalyCrystals.Length; i++)
                {
                    if (_anomalyCrystals[i] != null)
                    {
                        _anomalyCrystals[i].Rotate(0f, rot, 0f);
                        var p = _anomalyCrystals[i].localPosition;
                        p.y = 12.5f + Mathf.Sin(t * 1.4f + i) * 1.1f;
                        _anomalyCrystals[i].localPosition = p;
                    }
                    if (_anomalyShards == null) continue;
                    for (int s = 0; s < 3; s++)
                    {
                        int shardIdx = i * 3 + s;
                        if (shardIdx >= _anomalyShards.Length) break;
                        var shard = _anomalyShards[shardIdx];
                        if (shard == null) continue;
                        float ang = t * 0.9f + s * (Mathf.PI * 2f / 3f) + i;
                        shard.localPosition = new Vector3(Mathf.Cos(ang) * 7.2f, 8.5f + Mathf.Sin(t * 2f + s) * 1.4f, Mathf.Sin(ang) * 7.2f);
                        shard.Rotate(0f, rot * 1.8f, 0f);
                    }
                }
            }

            if (!WorldExportsReady) return;

            if (Nh44Native.nh44_world_sample_atmosphere(Day, (uint)MinuteOfDay, ref Policy, out WorldAtmosphere atm) != 0)
            {
                Atmosphere = atm;
                float dayT = Mathf.Clamp01((atm.sun_elevation + 0.15f) / 1.15f);
                float goldenT = Mathf.Clamp01(1f - Mathf.Abs(atm.sun_elevation - 0.18f) * 3.0f);

                if (_sunLight != null)
                {
                    float pitch = Mathf.Lerp(10f, 62f, Mathf.Clamp01(atm.sun_elevation));
                    _sunLight.transform.rotation = Quaternion.Euler(pitch, -38f, 0f);
                    Color baseSun = Color.Lerp(Palette.NightSun, Palette.SunWarm, dayT);
                    _sunLight.color = Color.Lerp(baseSun, Palette.DawnWarm, goldenT * 0.6f);
                    _sunLight.intensity = Mathf.Lerp(0.45f, 2.3f, dayT);
                }

                Color skyCol = Color.Lerp(Palette.NightSky, Palette.SkyCool, dayT);
                Color hazeCol = Color.Lerp(Palette.NightSky, Color.Lerp(Palette.HorizonHaze, Palette.DawnWarm, goldenT * 0.35f), dayT);
                if (atm.weather_id == 5) hazeCol = Color.Lerp(hazeCol, Palette.AnomalyViolet, 0.25f);
                else if (atm.weather_id == 3) hazeCol = Color.Lerp(hazeCol, Palette.FogMist, 0.55f);

                RenderSettings.ambientSkyColor = skyCol;
                RenderSettings.ambientEquatorColor = Color.Lerp(Palette.NightSky, Palette.EquatorWarm, dayT);
                RenderSettings.ambientGroundColor = Color.Lerp(Palette.Hex("#141820"), Palette.GroundBounce, dayT);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = hazeCol;
                RenderSettings.fogDensity = Mathf.Clamp(atm.fog_density + 0.00045f, 0.00045f, 0.0032f);
                if (_mainCam != null) _mainCam.backgroundColor = hazeCol;

                bool shouldNightLit = atm.sun_elevation < 0.22f;
                if (shouldNightLit != _nightActive)
                {
                    _nightActive = shouldNightLit;
                    ApplyNightLights(shouldNightLit);
                }

                if (_anomalyLights != null)
                {
                    float pulse = 2.0f + atm.magic_surge * 4.5f + Mathf.Sin(Time.unscaledTime * 2.5f) * 0.6f;
                    for (int i = 0; i < _anomalyCount; i++)
                    {
                        if (_anomalyLights[i] != null) _anomalyLights[i].intensity = pulse;
                    }
                }
            }

            if (Npcs != null && Npcs.Length > 0)
            {
                var a = Npcs[0];
                float d2 = Nh44Native.nh44_world_nearest_landmark(a.pos_x, a.pos_z, ref Policy, out WorldLandmark nearest);
                NearestLandmarkName = FictionalNamingRegistry.GetLandmarkName(nearest.id);
                NearestLandmarkDistM = Mathf.Sqrt(Mathf.Max(0f, d2));
            }
        }

        private void ApplyNightLights(bool on)
        {
            Color winEm = on ? Color.white * 1.45f : Color.black;
            Color glassEm = on ? Color.white * 1.25f : Color.black;
            if (_facadeWarmMat != null) _facadeWarmMat.SetColor(EmissionColorPropId, winEm);
            if (_facadeStoneMat != null) _facadeStoneMat.SetColor(EmissionColorPropId, winEm);
            if (_facadeSageMat != null) _facadeSageMat.SetColor(EmissionColorPropId, winEm);
            if (_facadeBrickMat != null) _facadeBrickMat.SetColor(EmissionColorPropId, winEm);
            if (_glassTowerMat != null) _glassTowerMat.SetColor(EmissionColorPropId, glassEm);
            if (_streetLampBulbMat != null) _streetLampBulbMat.SetColor(EmissionColorPropId, Palette.Hex("#FFD180") * (on ? 4.5f : 0.25f));
            if (_dhabaSignMat != null) _dhabaSignMat.SetColor(EmissionColorPropId, Palette.Hex("#FF9E3D") * (on ? 2.6f : 0.8f));
            if (_headlightMat != null) _headlightMat.SetColor(EmissionColorPropId, Palette.Hex("#FFF3D1") * (on ? 4.2f : 0.4f));
            if (_taillightMat != null) _taillightMat.SetColor(EmissionColorPropId, Palette.Hex("#FF3B30") * (on ? 3.2f : 0.35f));
        }

        private void UpdateArjunNeuralState()
        {
            if (Npcs == null || Npcs.Length == 0 || _nnWeights == null) return;
            var a = Npcs[0];
            Array.Clear(_nnFeatures, 0, _nnFeatures.Length);

            _nnFeatures[0] = Mathf.Clamp01(a.hunger / 100f);
            _nnFeatures[1] = Mathf.Clamp01(1f - a.energy / 100f);
            _nnFeatures[2] = 0.9f;
            _nnFeatures[8] = LabThreat >= 0f ? Mathf.Clamp01(LabThreat * 0.95f) : (Policy.recession_active != 0 ? 0.35f : 0.05f);
            _nnFeatures[10] = Mathf.Clamp01(a.happiness / 100f);
            _nnFeatures[11] = LabCuriosity >= 0f ? LabCuriosity : 0.5f;
            _nnFeatures[16] = 0.15f;
            _nnFeatures[17] = 0.65f;
            _nnFeatures[18] = Mathf.Clamp01(LabCourage);
            _nnFeatures[19] = 0.6f;
            _nnFeatures[24] = LabThreat >= 0f ? LabThreat : (Policy.recession_active != 0 ? 0.3f : 0.05f);
            _nnFeatures[44] = Mathf.Clamp01((a.monthly_rent_inr * Policy.property_price_mult) / Mathf.Max(1f, a.monthly_salary_inr) + (a.bank_balance_inr < 100000 ? 0.45f : 0.1f));
            _nnFeatures[50] = LabAnomaly >= 0f ? LabAnomaly : 0.05f;
            _nnFeatures[51] = LabAnomaly >= 0f ? LabAnomaly * 0.3f : 0.0f;
            _nnFeatures[58] = a.activity == 2 ? 0.7f : 0.3f;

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
                Vector3 pos = new Vector3(n.pos_x, 0f, n.pos_z);
                _npcVisuals[i].position = pos;

                float dx = n.target_x - n.pos_x;
                float dz = n.target_z - n.pos_z;
                if (dx * dx + dz * dz > 0.25f)
                {
                    _npcVisuals[i].rotation = Quaternion.LookRotation(new Vector3(dx, 0f, dz), Vector3.up);
                }

                if (i != 0 && _lastActivities[i] != n.activity)
                {
                    _lastActivities[i] = n.activity;
                    _mpb.SetColor(BaseColorPropId, Palette.ActivityColor(n.activity));
                    _npcBodyRenderers[i].SetPropertyBlock(_mpb);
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
        public void SetSpeedMultiplier(float mult)
        {
            SpeedMultiplier = mult;
            minutesPerSecond = DefaultMinutesPerSecond * mult;
        }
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
                // Hero cinematic angle sweeping down The Meridian Corridor into Keshvara, toll gate, kitchen & anomaly
                _mainCam.transform.position = new Vector3(-48f, 26f, 676f);
                _mainCam.transform.LookAt(new Vector3(4f, 8f, 758f));
            }
            else if (mode == 1)
            {
                // Low highway-level establishing shot looking north toward Velmora foothills
                _mainCam.transform.position = new Vector3(-6f, 8.5f, 682f);
                _mainCam.transform.LookAt(new Vector3(0f, 6f, 880f));
            }
            else if (mode == 2)
            {
                // Full Meridian Corridor sweep
                _mainCam.transform.position = new Vector3(-390f, 440f, 180f);
                _mainCam.transform.LookAt(new Vector3(0f, 0f, 820f));
            }
            else if (mode == 3 && Npcs != null && Npcs.Length > 0)
            {
                // Immediate snap to protagonist follow framing (smoothed in Update)
                var heroPos = new Vector3(Npcs[0].pos_x, 0f, Npcs[0].pos_z);
                _mainCam.transform.position = heroPos + new Vector3(-22f, 18f, -34f);
                _mainCam.transform.LookAt(heroPos + Vector3.up * 2f);
            }
            Vector3 eul = _mainCam.transform.eulerAngles;
            _camYaw = eul.y;
            _camPitch = eul.x > 180f ? eul.x - 360f : eul.x;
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
