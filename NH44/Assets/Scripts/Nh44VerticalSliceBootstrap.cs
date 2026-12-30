using System.Collections.Generic;
using NH44.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NH44
{
    /// <summary>
    /// Single runtime bootstrap that builds the realistic Keshvara city district along
    /// The Meridian Corridor, applies the MonsoonSky shader + FastNoiseLite cloud texture,
    /// spawns real Blender assets (ChaiCart, Vahan Sedan, Copper Hearth), and wires the
    /// GTA 6-style bottom-left corner minimap.
    /// </summary>
    public sealed class Nh44VerticalSliceBootstrap : MonoBehaviour
    {
        [Header("Playability")]
        [SerializeField] private GraphicsPresetTier graphicsPreset = GraphicsPresetTier.High;
        [SerializeField] private float minutesPerSecond = 2f;

        [Header("Blender Assets (Auto-wired by NH44/Assemble Vertical Slice Scene)")]
        [SerializeField] private GameObject chaiCartPrefab;
        [SerializeField] private GameObject sedanPrefab;
        [SerializeField] private GameObject copperHearthPrefab;
        [SerializeField] private GameObject heroPrefab;

        [Header("CC0 Poly Haven PBR Textures (Auto-wired)")]
        [SerializeField] private Texture2D asphaltBase;
        [SerializeField] private Texture2D asphaltNormal;
        [SerializeField] private Texture2D paversBase;
        [SerializeField] private Texture2D paversNormal;
        [SerializeField] private Texture2D brickBase;
        [SerializeField] private Texture2D brickNormal;
        [SerializeField] private Texture2D plasterBase;
        [SerializeField] private Texture2D plasterNormal;
        [SerializeField] private Texture2D woodBase;
        [SerializeField] private Texture2D woodNormal;

        // Integrated NH44.Core subsystems
        private WorldClockService _clock;
        private AudioBusManager _audio;
        private AccessibilitySettings _accessibility;
        private LeftHandTrafficGraph _trafficGraph;
        private ChunkStreamingScheduler _streaming;
        private readonly List<ChunkStreamingRequest> _streamBuf = new List<ChunkStreamingRequest>(64);
        private DeterministicDistrictSeed _seed;
        private WorldEventScheduler _events;
        private NpcIdentityRecord _heroIdentity;
        private AiLodHysteresisController _aiLod;
        private SupernaturalAnomalyState _anomaly;
        private AbilityRuntime _abilities;
        private HollowExpanseDungeonState _dungeon;
        private QuestGraphState _quest;
        private EconomyLedger _economy;
        private ProtagonistRoster _roster;

        // City layout & scene objects
        private CityLayoutData _city;
        private CityMaterialLibrary _mats;
        private Transform _root;
        private ThirdPersonMotor _playerMotor;
        private CityActorRig _heroRig;
        private Transform _heroModelRoot;
        private Transform _heroContactShadow;
        private Transform _boneHips, _boneChest, _boneUpLegL, _boneUpLegR, _boneLowLegL, _boneLowLegR, _boneUpArmL, _boneUpArmR;
        private Quaternion _restHips, _restChest, _restUpLegL, _restUpLegR, _restLowLegL, _restLowLegR, _restUpArmL, _restUpArmR;
        private float _heroAnimPhase;
        private Camera _cam;
        private Nh44Minimap _minimap;
        private Nh44AtmosphereShowcase _atmosphere;
        private Transform _anomalyOrb;
        private Transform _anomalyRing;
        private Transform _rainFollow;
        private ParticleSystem _tireSpray;
        private Material _skyMat;
        private Texture2D _weatherTex;
        private readonly List<(Transform tr, TrafficLane lane, float t, float speed)> _vehicles =
            new List<(Transform, TrafficLane, float, float)>();
        private readonly List<Transform> _trafficTransforms = new List<Transform>();
        private readonly List<Nh44DrivableCar> _drivableCars = new List<Nh44DrivableCar>();
        private Nh44DrivableCar _activeCar;
        private Nh44DrivableCar _nearbyCar;

        private struct PedestrianAgent
        {
            public CityActorRig Rig;
            public Vector3 Start;
            public Vector3 End;
            public float Speed;
            public bool HeadingToEnd;
            public float WaitTimer;
        }
        private readonly List<PedestrianAgent> _pedestrians = new List<PedestrianAgent>();

        // Camera orbit state (GTA-style smooth over-the-shoulder)
        private float _camYaw = 8f;
        private float _camPitch = 14f;
        private float _camDist = 6.2f;

        private string _lastStatus = "WASD Move • RMB/Q/E Orbit • M Map";
        private AiLodTier _currentNpcTier = AiLodTier.Tier0FullNeural;
        private bool _showHud = true;

        private void Start()
        {
            FictionalNamingRegistry.EnsureLoaded();
            InitCoreSystems();
            SetupAtmosphere();
            _city = CityLayoutData.BuildKeshvara(KeshvaraVerticalSliceDescriptor.DistrictCenterZ);
            BuildKeshvaraCity();
            SpawnPedestrians();
            SetupPlayerAndCamera();
            SpawnTraffic();
            SetupMinimap();
            SetupShowcaseAtmosphere();
            Nh44Logger.Info("Bootstrap", "Keshvara city vertical slice assembled.", _roster.ActiveCharacterId);
        }

        private void SetupShowcaseAtmosphere()
        {
            float cz = KeshvaraVerticalSliceDescriptor.DistrictCenterZ;
            _atmosphere = gameObject.AddComponent<Nh44AtmosphereShowcase>();
            _atmosphere.Initialize(
                _cam,
                new Vector3(-20.5f, 0.2f, cz - 34f),
                new Vector3(-35f, 0.16f, cz - 12f),
                _anomalyOrb,
                cz);
        }

        private void OnDestroy()
        {
            if (_weatherTex != null) Destroy(_weatherTex);
            if (_skyMat != null) Destroy(_skyMat);
            _mats?.Dispose();
        }

        private void InitCoreSystems()
        {
            GraphicsQualityPresets.Apply(graphicsPreset);
            _clock = new WorldClockService(1, 1050f, minutesPerSecond); // 17:30 golden hour
            _audio = new AudioBusManager();
            _accessibility = new AccessibilitySettings();
            _accessibility.Clamp();

            _trafficGraph = LeftHandTrafficGraph.BuildKeshvaraVerticalSliceCorridor(
                KeshvaraVerticalSliceDescriptor.DistrictCenterZ,
                KeshvaraVerticalSliceDescriptor.CorridorLengthM);
            _streaming = new ChunkStreamingScheduler();
            _seed = new DeterministicDistrictSeed(4406UL);
            _events = new WorldEventScheduler();
            _events.Trigger(new ActiveWorldEvent
            {
                EventId = "evt.keshvara.bazaar_evening",
                Kind = WorldEventKind.MarketFair,
                RegionInternalId = KeshvaraVerticalSliceDescriptor.DistrictInternalId,
                RemainingMinutes = 180f,
                Severity01 = 0.45f
            });

            _heroIdentity = new NpcIdentityRecord
            {
                PersistentId = "char.npc_0",
                DisplayName = FictionalNamingRegistry.ProtagonistName,
                OccupationId = "occ.commuter",
                ResidenceLocationId = "city.keshvara",
                WorkplaceLocationId = "poi.keshvara_market",
                FactionId = "org.meridian_transit"
            };

            _aiLod = new AiLodHysteresisController();
            _anomaly = new SupernaturalAnomalyState
            {
                AnomalyInternalId = "poi.keshvara_anomaly",
                RegionInternalId = "region.hollow_expanse",
                State = AnomalyContainmentState.Active,
                Intensity01 = 0.65f,
                InfluenceRadiusM = 45f
            };
            _abilities = new AbilityRuntime();
            _dungeon = new HollowExpanseDungeonState();
            _dungeon.DiscoverEntrance("poi.keshvara_anomaly");

            _quest = new QuestGraphState
            {
                QuestInternalId = "quest.keshvara.first_signal",
                IsMainQuest = true,
                Objectives = new List<QuestObjectiveState>
                {
                    new QuestObjectiveState { ObjectiveId = "obj.visit_tea_cart", IsOptional = false },
                    new QuestObjectiveState { ObjectiveId = "obj.inspect_anomaly", IsOptional = false }
                }
            };
            _quest.Activate();

            _economy = new EconomyLedger(2500);
            _roster = new ProtagonistRoster();
            _roster.Register(new ProtagonistSlot
            {
                CharacterInternalId = "char.npc_1",
                LastWorldPosition = new Vector3(-20f, 0f, 740f),
                IsUnlocked = true
            });
        }

        private void SetupAtmosphere()
        {
            // Generate seamless cloud noise texture via FastNoiseLite
            var noise = new FastNoiseLite(4406);
            noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            noise.SetFractalOctaves(4);
            noise.SetFrequency(0.035f);

            const int res = 128;
            _weatherTex = new Texture2D(res, res, TextureFormat.R8, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var cols = new Color[res * res];
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float n = noise.GetNoise(x, y) * 0.5f + 0.5f;
                    cols[y * res + x] = new Color(n, n, n, 1f);
                }
            }
            _weatherTex.SetPixels(cols);
            _weatherTex.Apply();

            Shader skyShader = Shader.Find("NH44/Monsoon Sky");
            Color horizon = new Color(0.84f, 0.72f, 0.58f);
            if (skyShader != null)
            {
                _skyMat = new Material(skyShader);
                _skyMat.SetVector("_SunDir", new Vector3(-0.62f, 0.36f, 0.70f).normalized);
                _skyMat.SetVector("_Climate", new Vector4(0.85f, 0.72f, 0.38f, 0.30f)); // golden hour + light monsoon clouds
                _skyMat.SetColor("_Horizon", horizon);
                _skyMat.SetTexture("_Weather", _weatherTex);
                RenderSettings.skybox = _skyMat;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = horizon;
            RenderSettings.fogDensity = 0.0024f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.SkyCool * 0.9f;
            RenderSettings.ambientEquatorColor = Palette.EquatorWarm * 0.85f;
            RenderSettings.ambientGroundColor = Palette.GroundBounce;

            SetupPostProcessingAndProbe();
            SetupMonsoonRain();
        }

        private void SetupPostProcessingAndProbe()
        {
            var volGo = new GameObject("NH44_PostProcess_Volume");
            volGo.transform.SetParent(transform, false);
            var vol = volGo.AddComponent<UnityEngine.Rendering.Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            vol.profile = profile;

            var tone = profile.Add<UnityEngine.Rendering.Universal.Tonemapping>(true);
            tone.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.ACES);

            var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.36f);
            bloom.scatter.Override(0.65f);

            var color = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            color.postExposure.Override(0.12f);
            color.contrast.Override(12f);
            color.saturation.Override(10f);

            var vig = profile.Add<UnityEngine.Rendering.Universal.Vignette>(true);
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.45f);

            // Box reflection probe centered on the Ember Chai Cart + Copper Hearth hero corner
            var probeGo = new GameObject("NH44_HeroReflectionProbe");
            probeGo.transform.SetParent(transform, false);
            probeGo.transform.position = new Vector3(-22f, 2.5f, KeshvaraVerticalSliceDescriptor.DistrictCenterZ - 24f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
            probe.size = new Vector3(110f, 36f, 140f);
            probe.resolution = 256;
            probe.RenderProbe();
        }

        private void SetupMonsoonRain()
        {
            var rainGo = new GameObject("NH44_MonsoonRain");
            rainGo.transform.SetParent(transform, false);
            _rainFollow = rainGo.transform;

            var ps = rainGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 0.65f;
            main.startSpeed = 26f;
            main.startSize = 0.016f;
            main.startColor = new Color(0.84f, 0.90f, 0.98f, 0.22f);
            main.maxParticles = 420;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emit = ps.emission;
            emit.rateOverTime = 240f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 1f, 36f);

            rainGo.transform.rotation = Quaternion.Euler(96f, 0f, -8f);

            var rend = rainGo.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 2.4f;
            rend.velocityScale = 0.04f;
            Shader unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (unlit != null)
            {
                var mat = new Material(unlit);
                mat.SetFloat("_Surface", 1f); // Transparent
                mat.SetFloat("_Blend", 0f);   // Alpha
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetColor("_BaseColor", new Color(0.84f, 0.90f, 0.98f, 0.18f));
                rend.sharedMaterial = mat;
            }
        }

        private void BuildKeshvaraCity()
        {
            _root = new GameObject("Keshvara_City_Root").transform;
            float cz = KeshvaraVerticalSliceDescriptor.DistrictCenterZ;

            // Procedural PBR + normal map material library upgraded with real CC0 Poly Haven scans
            _mats = new CityMaterialLibrary();
            ApplyScannedTex(_mats.UrbanAsphalt, asphaltBase, asphaltNormal, new Vector2(22f, 38f), 0.34f, 0.85f, new Color(0.72f, 0.72f, 0.70f));
            ApplyScannedTex(_mats.CityRoad, asphaltBase, asphaltNormal, new Vector2(14f, 24f), 0.42f, 0.90f, new Color(0.56f, 0.58f, 0.62f));
            ApplyScannedTex(_mats.SidewalkPavers, paversBase, paversNormal, new Vector2(2f, 130f), 0.28f, 0.78f, new Color(0.92f, 0.90f, 0.86f));
            ApplyScannedTex(_mats.BazaarTiles, paversBase, paversNormal, new Vector2(12f, 16f), 0.30f, 0.75f, new Color(0.94f, 0.82f, 0.68f));
            ApplyScannedTex(_mats.FacadeWalls[0], plasterBase, plasterNormal, new Vector2(2f, 2f), 0.14f, 0.70f, new Color(0.88f, 0.69f, 0.52f));
            ApplyScannedTex(_mats.FacadeWalls[1], plasterBase, plasterNormal, new Vector2(2f, 2f), 0.12f, 0.65f, new Color(0.90f, 0.86f, 0.78f));
            ApplyScannedTex(_mats.FacadeWalls[2], plasterBase, plasterNormal, new Vector2(2f, 2f), 0.14f, 0.68f, new Color(0.62f, 0.72f, 0.64f));
            ApplyScannedTex(_mats.FacadeWalls[3], brickBase, brickNormal, new Vector2(3f, 2.5f), 0.16f, 0.95f, Color.white);
            ApplyScannedTex(_mats.FacadeWalls[4], plasterBase, plasterNormal, new Vector2(2f, 2f), 0.18f, 0.65f, new Color(0.70f, 0.72f, 0.75f));
            ApplyScannedTex(_mats.Bark, woodBase, woodNormal, new Vector2(1.5f, 3f), 0.10f, 0.85f, new Color(0.85f, 0.72f, 0.60f));
            var groundMat = Palette.MakeFarmlandMaterial(14f, 14f);
            var urbanGroundMat = _mats.UrbanAsphalt;
            var highwayMat = Palette.MakeHighwayMaterial("M_Highway_Spine", 18f, true);
            var cityRoadMat = _mats.CityRoad;
            var stripeMat = Palette.MakeLitMaterial("M_RoadStripe", new Color(0.86f, 0.84f, 0.76f), 0.22f);
            var sidewalkMat = _mats.SidewalkPavers;
            var plazaMat = _mats.BazaarTiles;
            var concreteMat = _mats.ConcreteTrim;
            var medianGrassMat = _mats.FoliageA;
            var waterMat = _mats.ReservoirWater;
            Shader resWaterShader = Shader.Find("NH44/Reservoir Water");
            if (resWaterShader != null)
            {
                waterMat = new Material(resWaterShader) { name = "M_ReservoirWater_FX" };
                waterMat.SetVector("_AnomalyPos", new Vector4(44f, 0.4f, cz + 72f, 1f));
            }
            var windowLitMat = _mats.WindowLit;
            var windowDarkMat = _mats.WindowDark;
            var metalMat = _mats.DarkMetal;
            var lampGlowMat = Palette.MakeEmissiveMaterial("M_LampGlow", new Color(1f, 0.92f, 0.72f), new Color(1f, 0.78f, 0.42f), 2.4f, 0.3f);
            var tankMat = _mats.DarkMetal;
            var trunkMat = _mats.Bark;
            var foliageA = _mats.FoliageA;
            var foliageB = _mats.FoliageB;
            var foliageDark = _mats.FoliageDark;
            Shader windShader = Shader.Find("NH44/Foliage Wind");
            if (windShader != null)
            {
                foliageA = new Material(windShader) { name = "M_FoliageWind_Neem" };
                foliageA.SetColor("_BaseColor", new Color(0.20f, 0.33f, 0.16f));
                foliageA.SetFloat("_WindSpeed", 1.35f);
                foliageA.SetFloat("_WindStrength", 0.10f);

                foliageB = new Material(windShader) { name = "M_FoliageWind_Euc" };
                foliageB.SetColor("_BaseColor", new Color(0.24f, 0.38f, 0.22f));
                foliageB.SetFloat("_WindSpeed", 1.65f);
                foliageB.SetFloat("_WindStrength", 0.13f);

                foliageDark = new Material(windShader) { name = "M_FoliageWind_Shade" };
                foliageDark.SetColor("_BaseColor", new Color(0.13f, 0.24f, 0.12f));
                foliageDark.SetFloat("_WindSpeed", 1.15f);
                foliageDark.SetFloat("_WindStrength", 0.08f);
            }
            var recessMat = _mats.StorefrontRecess;
            var anomMat = Palette.MakeEmissiveMaterial("M_AnomalyCore", new Color(0.35f, 0.12f, 0.65f), new Color(0.62f, 0.22f, 0.98f), 1.35f);
            var gantrySignMat = Palette.MakeLitMaterial("M_HighwayGreen", Palette.HighwayGreen, 0.22f);

            Material[] wallStyles = _mats.FacadeWalls;
            Material[] awningStyles = _mats.Awnings;

            // 1. Wide surrounding agricultural plain + flat urban apron
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground_Outskirts";
            ground.transform.SetParent(_root, false);
            ground.transform.position = new Vector3(0f, -0.02f, cz);
            ground.transform.localScale = new Vector3(110f, 1f, 110f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            AddBox("Ground_UrbanBase", new Vector3(0f, 0.0f, cz), new Vector3(236f, 0.04f, 412f), urbanGroundMat, true);

            // 2. Road network from CityLayoutData (exact 1:1 with minimap!)
            foreach (var r in _city.Roads)
            {
                float y = r.Kind == RoadKind.Highway ? 0.06f : (r.Kind == RoadKind.CrossStreet ? 0.045f : 0.04f);
                Material mat = r.Kind == RoadKind.Highway ? highwayMat : cityRoadMat;
                AddBox($"Road_{r.Name}", new Vector3(r.BoundsXZ.center.x, y, r.BoundsXZ.center.y),
                    new Vector3(r.BoundsXZ.width, 0.08f, r.BoundsXZ.height), mat, true);

                // Dashed centerlines on city avenues & cross streets
                if (r.Kind == RoadKind.Avenue)
                {
                    for (float z = r.BoundsXZ.yMin + 6f; z < r.BoundsXZ.yMax - 6f; z += 8f)
                        AddBox("Stripe", new Vector3(r.BoundsXZ.center.x, 0.086f, z), new Vector3(0.22f, 0.01f, 3.6f), stripeMat, false);
                }
                else if (r.Kind == RoadKind.CrossStreet)
                {
                    for (float x = r.BoundsXZ.xMin + 6f; x < r.BoundsXZ.xMax - 6f; x += 8f)
                    {
                        if (Mathf.Abs(x) < 12f) continue;
                        AddBox("Stripe", new Vector3(x, 0.09f, r.BoundsXZ.center.y), new Vector3(3.6f, 0.01f, 0.22f), stripeMat, false);
                    }
                    // Zebra crosswalks near the service roads
                    for (int s = -2; s <= 2; s++)
                    {
                        AddBox("Crosswalk", new Vector3(-15.5f, 0.092f, r.BoundsXZ.center.y + s * 1.4f), new Vector3(4.8f, 0.01f, 0.65f), stripeMat, false);
                        AddBox("Crosswalk", new Vector3(15.5f, 0.092f, r.BoundsXZ.center.y + s * 1.4f), new Vector3(4.8f, 0.01f, 0.65f), stripeMat, false);
                    }
                }
            }

            // Highway raised median with planted strip + service road sidewalks
            AddBox("Highway_MedianCurb", new Vector3(0f, 0.24f, cz), new Vector3(1.1f, 0.36f, _city.WorldBoundsXZ.height), concreteMat, true);
            AddBox("Highway_MedianStrip", new Vector3(0f, 0.43f, cz), new Vector3(0.65f, 0.06f, _city.WorldBoundsXZ.height), medianGrassMat, false);
            AddBox("Sidewalk_West", new Vector3(-20.2f, 0.11f, cz), new Vector3(3.1f, 0.18f, _city.WorldBoundsXZ.height - 10f), sidewalkMat, true);
            AddBox("Sidewalk_East", new Vector3(20.2f, 0.11f, cz), new Vector3(3.1f, 0.18f, _city.WorldBoundsXZ.height - 10f), sidewalkMat, true);

            // 3. Plazas & Reservoir
            foreach (var p in _city.Plazas)
            {
                if (p.IsWater)
                {
                    AddBox("Reservoir_Rim", new Vector3(p.BoundsXZ.center.x, 0.18f, p.BoundsXZ.center.y),
                        new Vector3(p.BoundsXZ.width + 4f, 0.36f, p.BoundsXZ.height + 4f), concreteMat, true);
                    AddBox("Reservoir_Water", new Vector3(p.BoundsXZ.center.x, 0.28f, p.BoundsXZ.center.y),
                        new Vector3(p.BoundsXZ.width, 0.2f, p.BoundsXZ.height), waterMat, false);
                }
                else
                {
                    AddBox($"Plaza_{p.Name}", new Vector3(p.BoundsXZ.center.x, 0.09f, p.BoundsXZ.center.y),
                        new Vector3(p.BoundsXZ.width, 0.14f, p.BoundsXZ.height), plazaMat, true);
                }
            }

            // 4. Multi-story Keshvara city buildings (with awnings, windows, parapets, rooftop tanks)
            for (int i = 0; i < _city.Buildings.Count; i++)
            {
                var b = _city.Buildings[i];
                var mat = wallStyles[b.StyleIndex % wallStyles.Length];
                float cx = b.BoundsXZ.center.x;
                float czb = b.BoundsXZ.center.y;

                // Main mass
                AddBox($"Bldg_{i}", new Vector3(cx, b.Height * 0.5f, czb),
                    new Vector3(b.BoundsXZ.width, b.Height, b.BoundsXZ.height), mat, true);

                // Roof parapet rim
                AddBox($"Parapet_{i}", new Vector3(cx, b.Height + 0.32f, czb),
                    new Vector3(b.BoundsXZ.width + 0.25f, 0.64f, b.BoundsXZ.height + 0.25f), concreteMat, false);

                // Rooftop water tank (signature North Indian silhouette)
                if (i % 2 == 0)
                {
                    var tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    tank.name = $"Tank_{i}";
                    tank.transform.SetParent(_root, false);
                    tank.transform.position = new Vector3(cx + (b.FacesEast ? -1.4f : 1.4f), b.Height + 1.25f, czb);
                    tank.transform.localScale = new Vector3(1.4f, 0.9f, 1.4f);
                    Destroy(tank.GetComponent<Collider>());
                    tank.GetComponent<Renderer>().sharedMaterial = tankMat;
                }

                // Ground-floor shopfront recess, fascia band & angled striped awning
                float faceSign = b.FacesEast ? 1f : -1f;
                float faceX = cx + faceSign * (b.BoundsXZ.width * 0.5f + 0.04f);
                if (b.IsCommercial)
                {
                    AddBox("ShopRecess", new Vector3(faceX + faceSign * 0.02f, 1.55f, czb),
                        new Vector3(0.12f, 2.7f, Mathf.Max(4.2f, b.BoundsXZ.height - 2.0f)), recessMat, false);
                    // Structural colonnade pillars breaking up the wide box
                    int pillars = Mathf.Max(2, Mathf.FloorToInt(b.BoundsXZ.height / 4.2f));
                    for (int pc = 0; pc <= pillars; pc++)
                    {
                        float pz = Mathf.Lerp(b.BoundsXZ.yMin + 0.9f, b.BoundsXZ.yMax - 0.9f, pc / (float)pillars);
                        AddBox("Pillar", new Vector3(faceX + faceSign * 0.18f, 1.65f, pz),
                            new Vector3(0.32f, 3.2f, 0.32f), concreteMat, false);
                    }
                    // Fascia signage lintel strip
                    AddBox("Fascia", new Vector3(faceX + faceSign * 0.20f, 3.25f, czb),
                        new Vector3(0.36f, 0.48f, b.BoundsXZ.height + 0.15f), concreteMat, false);
                }

                if (b.HasAwning)
                {
                    var awnMat = awningStyles[i % awningStyles.Length];
                    var awn = AddBox($"Awning_{i}", new Vector3(cx + faceSign * (b.BoundsXZ.width * 0.5f + 0.95f), 2.92f, czb),
                        new Vector3(1.9f, 0.10f, Mathf.Max(3.6f, b.BoundsXZ.height - 1.5f)), awnMat, false);
                    awn.transform.rotation = Quaternion.Euler(0f, 0f, faceSign * -12f);
                }

                // Upper-floor cornices, balconies, window frames & mullioned glass panes
                for (int fl = 1; fl < b.Floors; fl++)
                {
                    float floorY = fl * 3.4f;
                    // Floor slab cornice band
                    AddBox("Cornice", new Vector3(cx, floorY, czb),
                        new Vector3(b.BoundsXZ.width + 0.34f, 0.24f, b.BoundsXZ.height + 0.34f), concreteMat, false);

                    // Projecting balcony with thin metal rail on alternating floors
                    if (fl == 1 && b.BoundsXZ.height > 8f)
                    {
                        float balX = faceX + faceSign * 0.65f;
                        AddBox("BalconySlab", new Vector3(balX, floorY + 0.08f, czb),
                            new Vector3(1.25f, 0.18f, b.BoundsXZ.height * 0.62f), concreteMat, false);
                        AddBox("BalconyRailTop", new Vector3(faceX + faceSign * 1.22f, floorY + 0.96f, czb),
                            new Vector3(0.08f, 0.08f, b.BoundsXZ.height * 0.62f), metalMat, false);
                        AddBox("BalconyRailMid", new Vector3(faceX + faceSign * 1.22f, floorY + 0.52f, czb),
                            new Vector3(0.06f, 0.06f, b.BoundsXZ.height * 0.62f), metalMat, false);
                    }

                    float wy = floorY + 1.48f;
                    int cols = Mathf.Max(1, Mathf.FloorToInt(b.BoundsXZ.height / 3.2f));
                    for (int wc = 0; wc < cols; wc++)
                    {
                        float wz = b.BoundsXZ.yMin + 1.8f + wc * 3.0f;
                        if (wz > b.BoundsXZ.yMax - 1.4f) break;
                        bool lit = ((i * 13 + fl * 7 + wc * 3) % 3) != 0;
                        // Sill + lintel frame giving depth instead of flat sticker
                        AddBox("WinSill", new Vector3(faceX + faceSign * 0.10f, wy - 0.72f, wz), new Vector3(0.24f, 0.10f, 1.62f), concreteMat, false);
                        AddBox("Win", new Vector3(faceX + faceSign * 0.03f, wy, wz), new Vector3(0.08f, 1.32f, 1.42f), lit ? windowLitMat : windowDarkMat, false);
                    }
                }
            }

            // 5. Bazaar market stalls on Keshvara Central Bazaar plaza
            Vector3 bazaarCenter = new Vector3(41f, 0.16f, cz - 12f);
            for (int row = -1; row <= 1; row++)
            {
                if (row == 0) continue;
                for (int col = -2; col <= 2; col++)
                {
                    Vector3 sp = bazaarCenter + new Vector3(row * 8.5f, 0f, col * 7.8f);
                    AddBox("Stall_Base", sp + new Vector3(0f, 0.55f, 0f), new Vector3(2.8f, 1.1f, 4.2f), concreteMat, true);
                    AddBox("Stall_Canopy", sp + new Vector3(0f, 2.35f, 0f), new Vector3(3.6f, 0.14f, 5.0f), awningStyles[(col + 5 + row + 2) % awningStyles.Length], false);
                }
            }

            // 6. Real Blender Hero POIs
            // 6a. Keshvara Ember Chai Cart (recovered ChaiCart.fbx)
            Vector3 chaiPos = new Vector3(-20.5f, 0.2f, cz - 34f);
            SpawnOptionalPrefab(chaiCartPrefab != null ? chaiCartPrefab : Resources.Load<GameObject>("NH44/ChaiCart"),
                "POI_Keshvara_Ember_Chai_Cart", chaiPos, Quaternion.Euler(0f, 90f, 0f), 1.0f, true);

            // 6b. Copper Hearth Highway Kitchen (showcase env.keshvara_copper_hearth.fbx)
            Vector3 hearthPos = new Vector3(-35f, 0.16f, cz - 12f);
            if (copperHearthPrefab != null)
            {
                var hearth = SpawnOptionalPrefab(copperHearthPrefab, "POI_Copper_Hearth", hearthPos, Quaternion.Euler(0f, 90f, 0f), 1.0f, true);
                if (hearth != null)
                {
                    foreach (var r in hearth.GetComponentsInChildren<Renderer>(true))
                    {
                        string n = r.gameObject.name;
                        if (n.StartsWith("Wall_")) r.sharedMaterial = wallStyles[0];
                        else if (n.StartsWith("Dado_")) r.sharedMaterial = wallStyles[3];
                        else if (n.StartsWith("Apron_")) r.sharedMaterial = plazaMat;
                        else if (n.StartsWith("Roof_Slope")) r.sharedMaterial = wallStyles[3];
                        else if (n.Contains("Win_Glass") || n.Contains("LampCore")) r.sharedMaterial = windowLitMat;
                    }
                }
            }
            else
            {
                AddBox("CopperHearth_Fallback", hearthPos + new Vector3(0f, 2.2f, 0f), new Vector3(11f, 4.4f, 14f), wallStyles[3], true);
            }

            // 6c. South Toll Gate highway gantry (fictional Meridian Corridor signage)
            float tollZ = cz - 110f;
            AddBox("Toll_Pillar_L", new Vector3(-11.5f, 4.5f, tollZ), new Vector3(1.1f, 9f, 1.6f), concreteMat, true);
            AddBox("Toll_Pillar_R", new Vector3(11.5f, 4.5f, tollZ), new Vector3(1.1f, 9f, 1.6f), concreteMat, true);
            AddBox("Toll_Beam", new Vector3(0f, 8.2f, tollZ), new Vector3(24.5f, 1.6f, 0.9f), gantrySignMat, false);

            // 6d. Keshvara Reservoir Anomaly monolith & halo
            Vector3 anomPos = new Vector3(44f, 0.4f, cz + 72f);
            AddBox("Anomaly_Pedestal", anomPos, new Vector3(6.5f, 0.8f, 6.5f), concreteMat, true);
            var orb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            orb.name = "Hollow_Expanse_Monolith";
            orb.transform.SetParent(_root, false);
            orb.transform.position = anomPos + new Vector3(0f, 4.6f, 0f);
            orb.transform.localScale = new Vector3(2.2f, 5.8f, 2.2f);
            orb.transform.rotation = Quaternion.Euler(14f, 45f, 12f);
            orb.GetComponent<Renderer>().sharedMaterial = anomMat;
            _anomalyOrb = orb.transform;

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Hollow_Expanse_Ring";
            ring.transform.SetParent(_root, false);
            ring.transform.position = anomPos + new Vector3(0f, 4.6f, 0f);
            ring.transform.localScale = new Vector3(5.6f, 0.08f, 5.6f);
            Destroy(ring.GetComponent<Collider>());
            ring.GetComponent<Renderer>().sharedMaterial = anomMat;
            _anomalyRing = ring.transform;

            // 7. Streetlamps
            foreach (var lp in _city.LampSpots)
            {
                AddBox("LampPole", lp + new Vector3(0f, 3.2f, 0f), new Vector3(0.14f, 6.4f, 0.14f), metalMat, false);
                AddBox("LampArm", lp + new Vector3(0f, 6.35f, 0f), new Vector3(Mathf.Abs(lp.x) < 1f ? 2.4f : 1.1f, 0.10f, 0.14f), metalMat, false);
                AddBox("LampHead", lp + new Vector3(0f, 6.26f, 0f), new Vector3(Mathf.Abs(lp.x) < 1f ? 2.2f : 0.7f, 0.08f, 0.28f), lampGlowMat, false);
            }

            // 8. Organic multi-cluster neem / eucalyptus trees (replaces lollipop spheres!)
            for (int i = 0; i < _city.TreeSpots.Count; i++)
            {
                var tp = _city.TreeSpots[i];
                var treeRoot = new GameObject($"Tree_{i}").transform;
                treeRoot.SetParent(_root, false);
                treeRoot.position = tp;
                treeRoot.rotation = Quaternion.Euler(0f, (i * 67) % 360, 0f);

                // Planter curb around sidewalk trees
                if (Mathf.Abs(tp.x) < 25f)
                {
                    AddLocalPart(treeRoot, PrimitiveType.Cylinder, "Curb", new Vector3(0f, 0.16f, 0f), new Vector3(1.55f, 0.16f, 1.55f), Quaternion.identity, concreteMat);
                    AddLocalPart(treeRoot, PrimitiveType.Cylinder, "Soil", new Vector3(0f, 0.24f, 0f), new Vector3(1.30f, 0.09f, 1.30f), Quaternion.identity, trunkMat);
                }

                // Slightly leaning tapered trunk + branching limbs
                float h = 2.0f + (i % 3) * 0.25f;
                AddLocalPart(treeRoot, PrimitiveType.Capsule, "Trunk", new Vector3(0f, h * 0.8f, 0f), new Vector3(0.42f, h, 0.42f), Quaternion.Euler((i % 2 == 0 ? 4f : -3f), 0f, (i % 3 - 1) * 3f), trunkMat);
                AddLocalPart(treeRoot, PrimitiveType.Capsule, "BranchA", new Vector3(0.42f, h * 1.45f, 0.22f), new Vector3(0.20f, 0.85f, 0.20f), Quaternion.Euler(22f, 0f, -34f), trunkMat);
                AddLocalPart(treeRoot, PrimitiveType.Capsule, "BranchB", new Vector3(-0.38f, h * 1.38f, -0.20f), new Vector3(0.18f, 0.78f, 0.18f), Quaternion.Euler(-20f, 0f, 32f), trunkMat);

                // Layered multi-cluster canopy for rich organic silhouette
                Material mainLeaf = (i % 2 == 0) ? foliageA : foliageB;
                float cy = h * 1.95f;
                AddLocalPart(treeRoot, PrimitiveType.Sphere, "CrownCore", new Vector3(0f, cy - 0.15f, 0f), new Vector3(2.9f, 1.85f, 2.7f), Quaternion.identity, foliageDark);
                AddLocalPart(treeRoot, PrimitiveType.Sphere, "CrownTop", new Vector3(0.1f, cy + 0.85f, -0.1f), new Vector3(2.6f, 1.65f, 2.4f), Quaternion.identity, mainLeaf);
                AddLocalPart(treeRoot, PrimitiveType.Sphere, "CrownL", new Vector3(-1.15f, cy + 0.22f, 0.35f), new Vector3(2.25f, 1.55f, 2.15f), Quaternion.identity, mainLeaf);
                AddLocalPart(treeRoot, PrimitiveType.Sphere, "CrownR", new Vector3(1.18f, cy + 0.15f, -0.25f), new Vector3(2.35f, 1.50f, 2.10f), Quaternion.identity, mainLeaf);
                AddLocalPart(treeRoot, PrimitiveType.Sphere, "CrownF", new Vector3(-0.15f, cy + 0.18f, 1.08f), new Vector3(2.15f, 1.45f, 1.95f), Quaternion.identity, foliageB);
                AddLocalPart(treeRoot, PrimitiveType.Sphere, "CrownB", new Vector3(0.25f, cy + 0.30f, -1.05f), new Vector3(2.10f, 1.40f, 2.00f), Quaternion.identity, foliageA);
            }

            // 9. Parked drivable Vahan Sedans along curbs
            for (int i = 0; i < _city.ParkedCarSpots.Count; i++)
            {
                var pose = _city.ParkedCarSpots[i];
                Transform carTr = SpawnVehicleVisual($"Parked_Vahan_{i}", pose.position, pose.rotation, false);
                var drive = carTr.gameObject.AddComponent<Nh44DrivableCar>();
                _drivableCars.Add(drive);
            }

            // 10. Warm dusk point-light pools around hero social hubs
            AddWarmLight("Light_ChaiCart", chaiPos + new Vector3(0.4f, 2.8f, 0f), new Color(1f, 0.72f, 0.35f), 11f, 3.2f);
            AddWarmLight("Light_CopperHearth", hearthPos + new Vector3(6.5f, 3.6f, 0f), new Color(1f, 0.68f, 0.30f), 16f, 3.5f);
            AddWarmLight("Light_Bazaar_N", bazaarCenter + new Vector3(0f, 4.5f, 10f), new Color(1f, 0.78f, 0.46f), 18f, 2.8f);
            AddWarmLight("Light_Bazaar_S", bazaarCenter + new Vector3(0f, 4.5f, -10f), new Color(1f, 0.78f, 0.46f), 18f, 2.8f);
            AddWarmLight("Light_Anomaly", anomPos + new Vector3(0f, 5.2f, 0f), new Color(0.68f, 0.30f, 1f), 22f, 4.0f);
        }

        private void AddWarmLight(string name, Vector3 pos, Color col, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.position = pos;
            var lt = go.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = col;
            lt.range = range;
            lt.intensity = intensity;
            lt.shadows = LightShadows.None;
        }

        private void SpawnPedestrians()
        {
            float cz = KeshvaraVerticalSliceDescriptor.DistrictCenterZ;
            Color[] tops =
            {
                new Color(0.76f, 0.30f, 0.22f),
                new Color(0.16f, 0.48f, 0.46f),
                new Color(0.86f, 0.58f, 0.18f),
                new Color(0.32f, 0.44f, 0.62f),
                new Color(0.62f, 0.26f, 0.42f),
                new Color(0.38f, 0.54f, 0.34f),
                new Color(0.78f, 0.74f, 0.66f)
            };
            Color[] pants =
            {
                new Color(0.16f, 0.18f, 0.22f),
                new Color(0.24f, 0.22f, 0.20f),
                new Color(0.18f, 0.25f, 0.34f),
                new Color(0.32f, 0.26f, 0.22f)
            };
            Color skin = new Color(0.66f, 0.48f, 0.36f);
            Color hair = new Color(0.10f, 0.08f, 0.07f);

            // West & East sidewalk strollers + Central Bazaar browsers
            (Vector3 a, Vector3 b)[] routes =
            {
                (new Vector3(-21.0f, 0.20f, cz - 78f), new Vector3(-21.0f, 0.20f, cz - 14f)),
                (new Vector3(-19.5f, 0.20f, cz - 10f), new Vector3(-19.5f, 0.20f, cz + 48f)),
                (new Vector3(-20.4f, 0.20f, cz + 42f), new Vector3(-20.4f, 0.20f, cz + 96f)),
                (new Vector3(-21.1f, 0.20f, cz - 125f), new Vector3(-21.1f, 0.20f, cz - 62f)),
                (new Vector3(19.6f, 0.20f, cz - 88f), new Vector3(19.6f, 0.20f, cz - 18f)),
                (new Vector3(20.8f, 0.20f, cz - 14f), new Vector3(20.8f, 0.20f, cz + 56f)),
                (new Vector3(20.1f, 0.20f, cz + 44f), new Vector3(20.1f, 0.20f, cz + 104f)),
                (new Vector3(36f, 0.16f, cz - 30f), new Vector3(36f, 0.16f, cz + 8f)),
                (new Vector3(45f, 0.16f, cz + 6f), new Vector3(45f, 0.16f, cz - 28f)),
                (new Vector3(40f, 0.16f, cz - 24f), new Vector3(40f, 0.16f, cz + 4f)),
                (new Vector3(-31f, 0.16f, cz - 22f), new Vector3(-31f, 0.16f, cz - 4f)),
                (new Vector3(-26f, 0.16f, cz - 6f), new Vector3(-42f, 0.16f, cz - 6f))
            };

            for (int i = 0; i < routes.Length; i++)
            {
                var r = routes[i];
                var rig = CityActorRig.Build(
                    _root,
                    $"NPC_Citizen_{i}",
                    tops[i % tops.Length],
                    pants[i % pants.Length],
                    skin,
                    hair,
                    false);
                float startT = (i * 0.29f) % 1f;
                rig.Root.position = Vector3.Lerp(r.a, r.b, startT);
                _pedestrians.Add(new PedestrianAgent
                {
                    Rig = rig,
                    Start = r.a,
                    End = r.b,
                    Speed = 1.25f + (i % 4) * 0.22f,
                    HeadingToEnd = (i % 2) == 0,
                    WaitTimer = 0f
                });
            }
        }

        private GameObject SpawnOptionalPrefab(GameObject prefab, string name, Vector3 pos, Quaternion rot, float scale, bool ensureCollider)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab, pos, rot, _root);
            go.name = name;
            go.transform.localScale = Vector3.one * scale;
            if (ensureCollider && go.GetComponentInChildren<Collider>() == null)
                go.AddComponent<BoxCollider>();
            HideCollisionProxies(go);
            return go;
        }

        private static void HideCollisionProxies(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name.EndsWith("_Col", System.StringComparison.OrdinalIgnoreCase))
                    r.enabled = false;
            }
        }

        private Transform SpawnVehicleVisual(string name, Vector3 pos, Quaternion rot, bool isBus)
        {
            if (!isBus && sedanPrefab != null)
            {
                var go = Instantiate(sedanPrefab, pos, rot, _root);
                go.name = name;
                HideCollisionProxies(go);
                return go.transform;
            }

            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(_root, false);
            box.transform.position = pos + Vector3.up * (isBus ? 1.4f : 0.7f);
            box.transform.rotation = rot;
            box.transform.localScale = isBus ? new Vector3(2.4f, 2.8f, 9.5f) : new Vector3(1.85f, 1.4f, 4.2f);
            Destroy(box.GetComponent<Collider>());
            box.GetComponent<Renderer>().sharedMaterial = Palette.MakeLitMaterial(
                isBus ? "M_BusGreen" : "M_CarSilver",
                isBus ? Palette.HighwayGreen : Palette.ConcreteLight,
                0.55f, 0.25f);
            return box.transform;
        }

        private void SetupPlayerAndCamera()
        {
            float cz = KeshvaraVerticalSliceDescriptor.DistrictCenterZ;
            var playerGo = new GameObject("Player_Hero");
            playerGo.transform.SetParent(_root, false);
            playerGo.transform.position = new Vector3(-20.6f, 0.20f, cz - 41.5f);

            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.radius = 0.35f;

            if (heroPrefab != null)
            {
                _heroModelRoot = Instantiate(heroPrefab, playerGo.transform).transform;
                _heroModelRoot.name = "Arnav_Verma_Rig";
                _heroModelRoot.localPosition = Vector3.zero;
                _heroModelRoot.localRotation = Quaternion.identity;

                ApplyHeroRimMaterials(_heroModelRoot);

                // Cache Blender armature bones for procedural locomotion while waiting for mocap Animator
                _boneHips = FindBone(_heroModelRoot, "Hips");
                _boneChest = FindBone(_heroModelRoot, "Chest");
                _boneUpLegL = FindBone(_heroModelRoot, "UpperLeg.L");
                _boneUpLegR = FindBone(_heroModelRoot, "UpperLeg.R");
                _boneLowLegL = FindBone(_heroModelRoot, "LowerLeg.L");
                _boneLowLegR = FindBone(_heroModelRoot, "LowerLeg.R");
                _boneUpArmL = FindBone(_heroModelRoot, "UpperArm.L");
                _boneUpArmR = FindBone(_heroModelRoot, "UpperArm.R");
                if (_boneHips != null) _restHips = _boneHips.localRotation;
                if (_boneChest != null) _restChest = _boneChest.localRotation;
                if (_boneUpLegL != null) _restUpLegL = _boneUpLegL.localRotation;
                if (_boneUpLegR != null) _restUpLegR = _boneUpLegR.localRotation;
                if (_boneLowLegL != null) _restLowLegL = _boneLowLegL.localRotation;
                if (_boneLowLegR != null) _restLowLegR = _boneLowLegR.localRotation;
                if (_boneUpArmL != null) _restUpArmL = _boneUpArmL.localRotation;
                if (_boneUpArmR != null) _restUpArmR = _boneUpArmR.localRotation;
            }
            else
            {
                _heroRig = CityActorRig.Build(
                    playerGo.transform,
                    "HeroRig",
                    new Color(0.14f, 0.40f, 0.56f),   // deep corridor teal-blue jacket
                    new Color(0.16f, 0.17f, 0.20f),   // charcoal trousers
                    new Color(0.66f, 0.48f, 0.36f),   // warm skin tone
                    new Color(0.09f, 0.08f, 0.07f),   // dark hair
                    true);
            }

            _playerMotor = playerGo.AddComponent<ThirdPersonMotor>();
            _heroContactShadow = BuildHeroContactShadow(playerGo.transform);
            _tireSpray = BuildTireSpray();
            _cam = Camera.main;
            if (_cam != null)
            {
                _cam.fieldOfView = 58f;
                _cam.farClipPlane = 1600f;
            }
        }

        private void SpawnTraffic()
        {
            for (int i = 0; i < _trafficGraph.Lanes.Count; i++)
            {
                var lane = _trafficGraph.Lanes[i];
                for (int v = 0; v < 2; v++)
                {
                    bool isBus = !lane.IsServiceRoad && v == 1;
                    Transform tr = SpawnVehicleVisual($"Traffic_{lane.LaneId}_{v}", Vector3.zero, Quaternion.identity, isBus);
                    float startT = (v * 0.5f + _seed.NextFloat01() * 0.35f) % 1f;
                    _vehicles.Add((tr, lane, startT, lane.SpeedLimitMps * (0.65f + 0.25f * _seed.NextFloat01())));
                    _trafficTransforms.Add(tr);
                }
            }
        }

        private void SetupMinimap()
        {
            _minimap = gameObject.AddComponent<Nh44Minimap>();
            _minimap.Initialize(
                _city,
                _playerMotor != null ? _playerMotor.transform : null,
                _cam != null ? _cam.transform : null,
                _trafficTransforms,
                FictionalNamingRegistry.GetCityName(6));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _clock.Advance(dt);
            _abilities.Tick(dt);
            _events.AdvanceMinutes(dt * minutesPerSecond);

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && _playerMotor != null)
            {
                if (kb.hKey.wasPressedThisFrame)
                {
                    _showHud = !_showHud;
                    if (_minimap != null) _minimap.SetVisible(_showHud);
                }
                if (kb.spaceKey.wasPressedThisFrame) _playerMotor.BufferJump();
                if (kb.cKey.wasPressedThisFrame) _playerMotor.SetCrouch(!_playerMotor.IsCrouching);
                if (kb.f5Key.wasPressedThisFrame) SaveNow();
                if (kb.f9Key.wasPressedThisFrame) LoadNow();

                // Enter / exit nearby Vahan Sedan with [F]
                if (kb.fKey.wasPressedThisFrame)
                {
                    if (_activeCar != null)
                    {
                        _activeCar.SetOccupied(false);
                        _playerMotor.transform.position = _activeCar.GetExitPosition();
                        _playerMotor.gameObject.SetActive(true);
                        _activeCar = null;
                        if (_minimap != null) _minimap.SetTrackedTarget(_playerMotor.transform);
                    }
                    else if (_nearbyCar != null)
                    {
                        _activeCar = _nearbyCar;
                        _activeCar.SetOccupied(true);
                        _playerMotor.gameObject.SetActive(false);
                        if (_minimap != null) _minimap.SetTrackedTarget(_activeCar.transform);
                    }
                }

                // Camera orbit (Q/E or Right Mouse drag) + scroll zoom
                if (kb.qKey.isPressed) _camYaw -= 78f * dt;
                if (kb.eKey.isPressed) _camYaw += 78f * dt;
                if (mouse != null)
                {
                    if (mouse.rightButton.isPressed)
                    {
                        Vector2 delta = mouse.delta.ReadValue();
                        _camYaw += delta.x * 0.22f;
                        _camPitch = Mathf.Clamp(_camPitch - delta.y * 0.16f, 6f, 52f);
                    }
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f)
                        _camDist = Mathf.Clamp(_camDist - scroll * 0.008f, 4.0f, 16f);
                }

                bool mapClosed = _minimap == null || !_minimap.IsFullMapOpen;
                if (_activeCar != null)
                {
                    float throttle = 0f;
                    float steer = 0f;
                    if (mapClosed)
                    {
                        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
                        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;
                        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
                        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
                    }
                    _activeCar.TickDrive(throttle, steer, kb.spaceKey.isPressed, dt);
                    if (_cam != null)
                    {
                        float targetYaw = _activeCar.transform.eulerAngles.y;
                        _camYaw = Mathf.LerpAngle(_camYaw, targetYaw, Mathf.Clamp01(dt * 4.5f));
                        Quaternion rot = Quaternion.Euler(Mathf.Max(14f, _camPitch), _camYaw, 0f);
                        Vector3 pivot = _activeCar.transform.position + Vector3.up * 1.4f;
                        Vector3 desired = pivot + rot * new Vector3(0f, 0.9f, -Mathf.Max(7.5f, _camDist));
                        _cam.transform.position = Vector3.Lerp(_cam.transform.position, desired, Mathf.Clamp01(dt * 9f));
                        _cam.transform.LookAt(pivot + _activeCar.transform.forward * 4f);
                    }
                }
                else
                {
                    if (mapClosed)
                    {
                        Vector2 move = Vector2.zero;
                        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                        _playerMotor.TickMove(move, _cam != null ? _cam.transform : null, kb.leftShiftKey.isPressed, kb.leftCtrlKey.isPressed, dt);
                    }

                    if (_heroModelRoot != null)
                        AnimateHeroArmature(_playerMotor.PlanarSpeed, _playerMotor.IsCrouching, dt);
                    else if (_heroRig != null)
                        _heroRig.Animate(_playerMotor.PlanarSpeed, _playerMotor.IsCrouching, dt);

                    if (_cam != null)
                    {
                        Quaternion rot = Quaternion.Euler(_camPitch, _camYaw, 0f);
                        Vector3 pivot = _playerMotor.transform.position + Vector3.up * 1.55f;
                        Vector3 desired = pivot + rot * new Vector3(0.42f, 0.30f, -_camDist);
                        _cam.transform.position = Vector3.Lerp(_cam.transform.position, desired, Mathf.Clamp01(dt * 10f));
                        _cam.transform.LookAt(pivot + rot * new Vector3(0.42f, 0f, 3.0f));
                    }

                    // Find closest parked sedan for [F] prompt
                    _nearbyCar = null;
                    float bestDist = 4.2f;
                    for (int i = 0; i < _drivableCars.Count; i++)
                    {
                        float d = Vector3.Distance(_playerMotor.transform.position, _drivableCars[i].transform.position);
                        if (d < bestDist)
                        {
                            bestDist = d;
                            _nearbyCar = _drivableCars[i];
                        }
                    }
                }

                Vector3 trackPos = _activeCar != null ? _activeCar.transform.position : _playerMotor.transform.position;
                Vector3 trackFwd = _activeCar != null ? _activeCar.transform.forward * _activeCar.CurrentSpeedMps : _playerMotor.transform.forward * _playerMotor.PlanarSpeed;
                _streaming.GatherRequests(trackPos, trackFwd, _streamBuf);
                float distToAnom = _anomalyOrb != null ? Vector3.Distance(trackPos, _anomalyOrb.position) : 999f;
                _currentNpcTier = _aiLod.Evaluate(_currentNpcTier, distToAnom, false);
                if (distToAnom < 14f) _quest.CompleteObjective("obj.inspect_anomaly");
            }

            // Walking pedestrians on sidewalks & bazaar plaza
            for (int i = 0; i < _pedestrians.Count; i++)
            {
                var p = _pedestrians[i];
                if (p.WaitTimer > 0f)
                {
                    p.WaitTimer -= dt;
                    p.Rig.Animate(0f, false, dt);
                }
                else
                {
                    Vector3 target = p.HeadingToEnd ? p.End : p.Start;
                    Vector3 to = target - p.Rig.Root.position;
                    to.y = 0f;
                    if (to.magnitude < 0.45f)
                    {
                        p.HeadingToEnd = !p.HeadingToEnd;
                        p.WaitTimer = 1.4f;
                    }
                    else
                    {
                        Vector3 dir = to.normalized;
                        p.Rig.Root.position += dir * (p.Speed * dt);
                        p.Rig.Root.rotation = Quaternion.Slerp(p.Rig.Root.rotation, Quaternion.LookRotation(dir, Vector3.up), Mathf.Clamp01(dt * 8f));
                        p.Rig.Animate(p.Speed, false, dt);
                    }
                }
                _pedestrians[i] = p;
            }

            // Left-hand traffic loop
            for (int i = 0; i < _vehicles.Count; i++)
            {
                var item = _vehicles[i];
                float len = Mathf.Max(1f, Vector3.Distance(item.lane.Start, item.lane.End));
                float t = (item.t + (item.speed * dt) / len) % 1f;
                Vector3 pos = Vector3.Lerp(item.lane.Start, item.lane.End, t);
                bool isFallbackBox = item.tr.name.Contains("_1") && item.tr.GetComponent<MeshFilter>() != null;
                pos.y = isFallbackBox ? item.tr.localScale.y * 0.5f + 0.08f : 0.08f;
                item.tr.position = pos;
                Vector3 dir = (item.lane.End - item.lane.Start).normalized;
                if (dir.sqrMagnitude > 0.001f) item.tr.rotation = Quaternion.LookRotation(dir, Vector3.up);
                _vehicles[i] = (item.tr, item.lane, t, item.speed);
            }

            if (_anomalyOrb != null) _anomalyOrb.Rotate(0f, dt * 36f, 0f);
            if (_anomalyRing != null) _anomalyRing.Rotate(dt * 18f, dt * 28f, 0f);
            if (_rainFollow != null && _cam != null)
                _rainFollow.position = _cam.transform.position + new Vector3(0f, 11f, 4f);
            if (_atmosphere != null)
            {
                Vector3 viewer = _activeCar != null ? _activeCar.transform.position : (_playerMotor != null ? _playerMotor.transform.position : Vector3.zero);
                float spd = _activeCar != null ? _activeCar.CurrentSpeedMps : 0f;
                _atmosphere.TickDynamicEffects(viewer, Mathf.Abs(spd));
            }
            if (_tireSpray != null)
            {
                var emit = _tireSpray.emission;
                if (_activeCar != null && Mathf.Abs(_activeCar.CurrentSpeedMps) > 3.0f)
                {
                    _tireSpray.transform.position = _activeCar.transform.position - _activeCar.transform.forward * 2.1f + Vector3.up * 0.25f;
                    _tireSpray.transform.rotation = Quaternion.LookRotation(-_activeCar.transform.forward, Vector3.up);
                    emit.rateOverTime = Mathf.Clamp(Mathf.Abs(_activeCar.CurrentSpeedMps) * 4.5f, 8f, 65f);
                }
                else
                {
                    emit.rateOverTime = 0f;
                }
            }

            if (_minimap != null)
            {
                int h = ((int)_clock.MinuteOfDay / 60) % 24;
                int m = (int)_clock.MinuteOfDay % 60;
                string prompt = _activeCar != null
                    ? $"{_activeCar.SpeedKmh:0} km/h  •  [Space] Brake  •  [F] Exit"
                    : (_nearbyCar != null ? "[F] Drive Vahan Sedan" : "");
                _minimap.UpdateHudData(
                    $"Day {_clock.Day} • {h:00}:{m:00}",
                    FictionalNamingRegistry.FormatCurrency(_economy.BalanceMc),
                    $"Objective: {_quest.Status} — Ember Chai Cart",
                    _lastStatus,
                    prompt);
            }
        }

        private void SaveNow()
        {
            string path = System.IO.Path.Combine(Application.persistentDataPath, "nh44_vertical_slice.save.json");
            var env = new Nh44SaveEnvelope
            {
                day = _clock.Day,
                minuteOfDay = _clock.MinuteOfDay,
                heroEntityId = _roster.ActiveCharacterId,
                heroLocationId = "city.keshvara",
                heroPosX = _playerMotor.transform.position.x,
                heroPosZ = _playerMotor.transform.position.z
            };
            _lastStatus = LocalSaveSystem.SaveAtomic(path, env, out string err) ? "Saved OK" : $"Save Failed: {err}";
        }

        private void LoadNow()
        {
            string path = System.IO.Path.Combine(Application.persistentDataPath, "nh44_vertical_slice.save.json");
            if (LocalSaveSystem.LoadWithRecovery(path, out Nh44SaveEnvelope env, out bool fromBak, out string err))
            {
                _clock.Reset(env.day, env.minuteOfDay);
                _lastStatus = fromBak ? "Recovered from .bak" : "Loaded OK";
            }
            else
            {
                _lastStatus = $"Load Failed: {err}";
            }
        }

        private void ApplyHeroRimMaterials(Transform heroRoot)
        {
            Shader rimShader = Shader.Find("NH44/Character Rim");
            if (rimShader == null) return;

            var cache = new Dictionary<string, Material>();
            Material GetMat(string key, Color baseCol, float smooth, float metal, float wet, float rimStr, Color rimCol, float wrap, float bump)
            {
                if (cache.TryGetValue(key, out Material existing)) return existing;
                var m = new Material(rimShader) { name = "M_HeroRim_" + key };
                m.SetColor("_BaseColor", baseCol);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Wetness", wet);
                m.SetFloat("_RimPower", 2.9f);
                m.SetFloat("_RimStrength", rimStr);
                m.SetColor("_RimColor", rimCol);
                m.SetFloat("_WrapSSS", wrap);
                if (plasterNormal != null && bump > 0f)
                {
                    m.SetTexture("_BumpMap", plasterNormal);
                    m.SetTextureScale("_BumpMap", new Vector2(4f, 4f));
                    m.SetFloat("_BumpScale", bump);
                }
                cache[key] = m;
                return m;
            }

            Color coolRim = new Color(0.68f, 0.84f, 1.0f);
            Color warmRim = new Color(1.0f, 0.82f, 0.58f);

            foreach (var r in heroRoot.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                if (n.Contains("Bottle") && !n.Contains("Cap"))
                    r.sharedMaterial = GetMat("Steel", new Color(0.76f, 0.79f, 0.82f), 0.82f, 0.90f, 0.50f, 1.05f, coolRim, 0.0f, 0.0f);
                else if (n.Contains("Buckle"))
                    r.sharedMaterial = GetMat("Steel", new Color(0.76f, 0.79f, 0.82f), 0.82f, 0.90f, 0.50f, 1.05f, coolRim, 0.0f, 0.0f);
                else if (n.Contains("Reflect") || n.Contains("Accent") || n.Contains("Stripe") || n.Contains("Heel") || n.Contains("Cap"))
                    r.sharedMaterial = GetMat("Ochre", new Color(0.92f, 0.52f, 0.10f), 0.52f, 0.10f, 0.40f, 0.90f, warmRim, 0.25f, 0.12f);
                else if (n.Contains("Hood") || n.Contains("Collar") || n.Contains("Shirt"))
                    r.sharedMaterial = GetMat("HoodStone", new Color(0.82f, 0.74f, 0.60f), 0.16f, 0.0f, 0.35f, 0.78f, warmRim, 0.42f, 0.24f);
                else if (n.Contains("Yoke") || n.Contains("Hem") || n.Contains("Cuff"))
                    r.sharedMaterial = GetMat("JacketTrim", new Color(0.09f, 0.31f, 0.38f), 0.58f, 0.08f, 0.65f, 0.95f, coolRim, 0.12f, 0.22f);
                else if (n.Contains("Jacket") || n.Contains("Torso") || n.Contains("UpperArm"))
                    r.sharedMaterial = GetMat("Jacket", new Color(0.06f, 0.22f, 0.29f), 0.54f, 0.06f, 0.62f, 0.92f, coolRim, 0.10f, 0.26f);
                else if (n.Contains("Leather") || n.Contains("Belt") || n.Contains("CompStrap") || n.Contains("GrabLoop") || n.Contains("Sternum") || n.Contains("CargoFlap"))
                    r.sharedMaterial = GetMat("Leather", new Color(0.22f, 0.12f, 0.07f), 0.50f, 0.08f, 0.48f, 0.72f, warmRim, 0.05f, 0.22f);
                else if (n.Contains("Pack") || n.Contains("Backpack"))
                    r.sharedMaterial = GetMat("PackCanvas", new Color(0.21f, 0.19f, 0.17f), 0.18f, 0.0f, 0.52f, 0.70f, coolRim, 0.08f, 0.30f);
                else if (n.Contains("Sole"))
                    r.sharedMaterial = GetMat("Sole", new Color(0.88f, 0.86f, 0.80f), 0.28f, 0.0f, 0.40f, 0.55f, coolRim, 0.08f, 0.18f);
                else if (n.Contains("Shoe"))
                    r.sharedMaterial = GetMat("Shoe", new Color(0.16f, 0.17f, 0.20f), 0.44f, 0.05f, 0.48f, 0.65f, coolRim, 0.05f, 0.18f);
                else if (n.Contains("Hair") || n.Contains("Eye") || n.Contains("Brow"))
                    r.sharedMaterial = GetMat("Hair", new Color(0.06f, 0.05f, 0.045f), 0.62f, 0.05f, 0.65f, 1.05f, coolRim, 0.0f, 0.10f);
                else if (n.Contains("Head") || n.Contains("Neck") || n.Contains("Ear") || n.Contains("Nose") || n.Contains("Forearm") || n.Contains("Hand"))
                    r.sharedMaterial = GetMat("Skin", new Color(0.62f, 0.42f, 0.30f), 0.36f, 0.0f, 0.25f, 0.55f, warmRim, 0.35f, 0.0f);
                else
                    r.sharedMaterial = GetMat("CargoPants", new Color(0.15f, 0.17f, 0.15f), 0.16f, 0.0f, 0.45f, 0.60f, coolRim, 0.08f, 0.28f);
            }
        }

        private ParticleSystem BuildTireSpray()
        {
            var go = new GameObject("VFX_TireSpray");
            go.transform.SetParent(_root, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
            main.startColor = new Color(0.80f, 0.85f, 0.90f, 0.22f);
            main.maxParticles = 96;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emit = ps.emission;
            emit.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.6f, 0.15f, 0.2f);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            Shader unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (unlit != null)
            {
                var mat = new Material(unlit);
                mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetColor("_BaseColor", new Color(0.82f, 0.87f, 0.92f, 0.22f));
                rend.sharedMaterial = mat;
            }
            return ps;
        }

        private static Transform BuildHeroContactShadow(Transform parent)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return null;
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f - r) / r;
                    float dy = (y + 0.5f - r) / r;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * 0.62f));
                }
            }
            tex.Apply();

            var mat = new Material(unlit);
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 8;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0.55f));

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "HeroContactShadow";
            q.transform.SetParent(parent, false);
            q.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(0.95f, 0.95f, 1f);
            Destroy(q.GetComponent<Collider>());
            q.GetComponent<Renderer>().sharedMaterial = mat;
            return q.transform;
        }

        private static void ApplyScannedTex(Material mat, Texture2D baseTex, Texture2D normalTex, Vector2 tiling, float smoothness, float bumpScale, Color tint)
        {
            if (mat == null || baseTex == null) return;
            mat.SetTexture("_BaseMap", baseTex);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smoothness);
            if (normalTex != null)
            {
                mat.SetTexture("_BumpMap", normalTex);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
        }

        private static Transform FindBone(Transform root, string boneName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == boneName) return t;
            }
            return null;
        }

        private void AnimateHeroArmature(float planarSpeed, bool crouching, float dt)
        {
            float speedNorm = Mathf.Clamp01(planarSpeed / 6.5f);
            float freq = Mathf.Lerp(1.8f, 11.2f, speedNorm);
            _heroAnimPhase += dt * freq;

            float swing = Mathf.Sin(_heroAnimPhase) * Mathf.Lerp(0f, 34f, speedNorm);
            float kneeBendL = Mathf.Max(0f, -Mathf.Cos(_heroAnimPhase)) * 28f * speedNorm + (crouching ? 32f : 0f);
            float kneeBendR = Mathf.Max(0f, Mathf.Cos(_heroAnimPhase)) * 28f * speedNorm + (crouching ? 32f : 0f);
            float lean = crouching ? 14f : speedNorm * 6f;

            if (_boneUpLegL != null) _boneUpLegL.localRotation = _restUpLegL * Quaternion.Euler(swing - (crouching ? 26f : 0f), 0f, 0f);
            if (_boneUpLegR != null) _boneUpLegR.localRotation = _restUpLegR * Quaternion.Euler(-swing - (crouching ? 26f : 0f), 0f, 0f);
            if (_boneLowLegL != null) _boneLowLegL.localRotation = _restLowLegL * Quaternion.Euler(kneeBendL, 0f, 0f);
            if (_boneLowLegR != null) _boneLowLegR.localRotation = _restLowLegR * Quaternion.Euler(kneeBendR, 0f, 0f);
            if (_boneUpArmL != null) _boneUpArmL.localRotation = _restUpArmL * Quaternion.Euler(-swing * 0.75f, 0f, 0f);
            if (_boneUpArmR != null) _boneUpArmR.localRotation = _restUpArmR * Quaternion.Euler(swing * 0.75f, 0f, 0f);
            if (_boneChest != null) _boneChest.localRotation = _restChest * Quaternion.Euler(lean, 0f, 0f);
            if (_boneHips != null)
            {
                Vector3 p = _boneHips.localPosition;
                p.y = crouching ? 0.68f : 0.94f + (speedNorm > 0.05f ? Mathf.Abs(Mathf.Sin(_heroAnimPhase)) * 0.03f * speedNorm : 0f);
                _boneHips.localPosition = p;
                _boneHips.localRotation = _restHips;
            }
        }

        private static void AddLocalPart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private GameObject AddBox(string name, Vector3 pos, Vector3 scale, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(_root, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (!keepCollider) Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
