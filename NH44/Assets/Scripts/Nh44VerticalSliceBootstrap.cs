using System.Collections.Generic;
using NH44.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NH44
{
    /// <summary>
    /// Single runtime bootstrap that wires together all NH44.Core milestone modules (M1–M9)
    /// into a visible, playable Keshvara &amp; The Meridian Corridor blockout directly inside Unity.
    /// Does not require Blood native libraries, Blender FBX imports, or external assets.
    /// </summary>
    public sealed class Nh44VerticalSliceBootstrap : MonoBehaviour
    {
        [Header("Playability")]
        [SerializeField] private GraphicsPresetTier graphicsPreset = GraphicsPresetTier.High;
        [SerializeField] private float minutesPerSecond = 6f;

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
        private DeterministicActionArbitrator _arbitrator;
        private SupernaturalAnomalyState _anomaly;
        private AbilityRuntime _abilities;
        private HollowExpanseDungeonState _dungeon;
        private QuestGraphState _quest;
        private EconomyLedger _economy;
        private ProtagonistRoster _roster;

        // Scene objects
        private Transform _root;
        private ThirdPersonMotor _playerMotor;
        private Camera _cam;
        private Transform _anomalyOrb;
        private readonly List<(Transform tr, TrafficLane lane, float t, float speed)> _vehicles =
            new List<(Transform, TrafficLane, float, float)>();

        private string _lastStatus = "Ready";
        private AiLodTier _currentNpcTier = AiLodTier.Tier0FullNeural;
        private bool _showHud = true;

        private void Start()
        {
            FictionalNamingRegistry.EnsureLoaded();
            InitCoreSystems();
            BuildKeshvaraBlockout();
            SetupPlayerAndCamera();
            SpawnTraffic();
            Nh44Logger.Info("Bootstrap", "Keshvara vertical slice assembled.", _roster.ActiveCharacterId);
        }

        private void InitCoreSystems()
        {
            GraphicsQualityPresets.Apply(graphicsPreset);
            _clock = new WorldClockService(1, 1020f, minutesPerSecond); // 17:00 golden hour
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
            _heroIdentity.RecordMemory(new NpcMemoryEntry
            {
                EventTag = "arrived_keshvara",
                EntityId = "city.keshvara",
                Day = 1,
                Importance01 = 0.8f
            });

            _aiLod = new AiLodHysteresisController();
            _arbitrator = new DeterministicActionArbitrator();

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

        private void BuildKeshvaraBlockout()
        {
            _root = new GameObject("Keshvara_VerticalSlice_Root").transform;
            float cz = KeshvaraVerticalSliceDescriptor.DistrictCenterZ;

            var groundMat = Palette.MakeFarmlandMaterial(10f, 10f);
            var roadMat = Palette.MakeHighwayMaterial("M_VS_Highway", 14f, true);
            var concreteMat = Palette.MakeLitMaterial("M_VS_Concrete", Palette.Concrete, 0.16f);
            var roofMat = Palette.MakeLitMaterial("M_VS_Roof", Palette.BrickTerracotta, 0.25f);
            var ochreMat = Palette.MakeLitMaterial("M_VS_Ochre", Palette.AccentOchre, 0.3f);
            var anomMat = Palette.MakeEmissiveMaterial("M_VS_Anomaly", Palette.AnomalyViolet, Palette.AnomalyGlow, 2.5f);

            // Ground plane
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground_Keshvara";
            ground.transform.SetParent(_root, false);
            ground.transform.position = new Vector3(0f, 0f, cz);
            ground.transform.localScale = new Vector3(60f, 1f, 60f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            // Divided highway spine & median
            AddBox("Highway_Spine", new Vector3(0f, 0.05f, cz), new Vector3(17f, 0.1f, 400f), roadMat, true);
            AddBox("Highway_Median", new Vector3(0f, 0.35f, cz), new Vector3(0.8f, 0.7f, 400f), concreteMat, true);

            // Flanking service roads
            AddBox("ServiceRoad_West", new Vector3(-13.5f, 0.04f, cz), new Vector3(5.5f, 0.08f, 400f), concreteMat, true);
            AddBox("ServiceRoad_East", new Vector3(13.5f, 0.04f, cz), new Vector3(5.5f, 0.08f, 400f), concreteMat, true);

            // Place canonical vertical-slice POIs from KeshvaraVerticalSliceDescriptor
            foreach (var poi in KeshvaraVerticalSliceDescriptor.PointsOfInterest)
            {
                Vector3 wp = new Vector3(0f, 0f, cz) + poi.LocalOffsetM;
                if (poi.InternalId == "org.keshvara_tea")
                {
                    AddBox("POI_Keshvara_Ember_Chai_Cart", wp + new Vector3(0f, 0.7f, 0f), new Vector3(2.1f, 1.0f, 1.0f), ochreMat, true);
                    AddBox("POI_Chai_Canopy", wp + new Vector3(0f, 2.1f, 0f), new Vector3(2.4f, 0.1f, 1.3f), roofMat, false);
                }
                else if (poi.InternalId == "poi.keshvara_dhaba")
                {
                    // Accessible Copper Hearth Highway Kitchen with open doorway
                    AddBox("Kitchen_Floor", wp + new Vector3(0f, 0.08f, 0f), new Vector3(14f, 0.16f, 11f), concreteMat, true);
                    AddBox("Kitchen_Wall_Back", wp + new Vector3(0f, 2.0f, 3.85f), new Vector3(11.6f, 3.8f, 0.3f), concreteMat, true);
                    AddBox("Kitchen_Wall_L", wp + new Vector3(-5.65f, 2.0f, 0f), new Vector3(0.3f, 3.8f, 7.7f), concreteMat, true);
                    AddBox("Kitchen_Wall_R", wp + new Vector3(5.65f, 2.0f, 0f), new Vector3(0.3f, 3.8f, 7.7f), concreteMat, true);
                    AddBox("Kitchen_Roof", wp + new Vector3(0f, 4.1f, 0f), new Vector3(13.4f, 0.35f, 10.6f), roofMat, false);
                    AddBox("Kitchen_Counter", wp + new Vector3(0f, 0.6f, 2.3f), new Vector3(7.2f, 1.0f, 0.85f), ochreMat, true);
                }
                else if (poi.InternalId == "poi.keshvara_toll")
                {
                    AddBox("Toll_Pillar_L", wp + new Vector3(-11f, 4.5f, 0f), new Vector3(1.2f, 9f, 1.8f), concreteMat, true);
                    AddBox("Toll_Pillar_R", wp + new Vector3(11f, 4.5f, 0f), new Vector3(1.2f, 9f, 1.8f), concreteMat, true);
                    AddBox("Toll_Beam", wp + new Vector3(0f, 8.8f, 0f), new Vector3(24f, 1.4f, 3.5f), ochreMat, false);
                }
                else if (poi.InternalId == "poi.keshvara_anomaly")
                {
                    AddBox("Hollow_Expanse_Gate_Base", wp + new Vector3(0f, 0.4f, 0f), new Vector3(12f, 0.8f, 12f), concreteMat, true);
                    var orb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    orb.name = "Hollow_Expanse_Monolith";
                    orb.transform.SetParent(_root, false);
                    orb.transform.position = wp + new Vector3(0f, 5.5f, 0f);
                    orb.transform.localScale = new Vector3(2.4f, 6.2f, 2.4f);
                    orb.transform.rotation = Quaternion.Euler(12f, 45f, 10f);
                    orb.GetComponent<Renderer>().sharedMaterial = anomMat;
                    _anomalyOrb = orb.transform;
                }
                else
                {
                    AddBox($"POI_{poi.InternalId}", wp + new Vector3(0f, 2.5f, 0f), new Vector3(10f, 5f, 8f), concreteMat, true);
                }
            }
        }

        private void SetupPlayerAndCamera()
        {
            var playerGo = new GameObject("Player_Hero");
            playerGo.transform.SetParent(_root, false);
            playerGo.transform.position = new Vector3(-17.5f, 1.2f, KeshvaraVerticalSliceDescriptor.DistrictCenterZ - 32f);

            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.radius = 0.35f;

            var vis = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            vis.name = "HeroBody";
            vis.transform.SetParent(playerGo.transform, false);
            vis.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            vis.transform.localScale = new Vector3(0.75f, 0.9f, 0.75f);
            Destroy(vis.GetComponent<Collider>());
            vis.GetComponent<Renderer>().sharedMaterial = Palette.MakeLitMaterial("M_HeroGold", Palette.ArjunGold, 0.4f);

            _playerMotor = playerGo.AddComponent<ThirdPersonMotor>();
            _cam = Camera.main;
            if (_cam != null)
            {
                _cam.fieldOfView = _accessibility.FieldOfViewDeg;
                _cam.farClipPlane = 1500f;
            }
        }

        private void SpawnTraffic()
        {
            var carMat = Palette.MakeLitMaterial("M_VS_Car", Palette.ConcreteLight, 0.6f, 0.3f);
            var busMat = Palette.MakeLitMaterial("M_VS_Bus", Palette.HighwayGreen, 0.35f);
            for (int i = 0; i < _trafficGraph.Lanes.Count; i++)
            {
                var lane = _trafficGraph.Lanes[i];
                for (int v = 0; v < 2; v++)
                {
                    bool isBus = !lane.IsServiceRoad && v == 1;
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = $"Traffic_{lane.LaneId}_{v}";
                    go.transform.SetParent(_root, false);
                    go.transform.localScale = isBus ? new Vector3(2.4f, 2.8f, 9.5f) : new Vector3(1.85f, 1.4f, 4.2f);
                    Destroy(go.GetComponent<Collider>());
                    go.GetComponent<Renderer>().sharedMaterial = isBus ? busMat : carMat;
                    float startT = (v * 0.5f + _seed.NextFloat01() * 0.35f) % 1f;
                    _vehicles.Add((go.transform, lane, startT, lane.SpeedLimitMps * (0.7f + 0.25f * _seed.NextFloat01())));
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _clock.Advance(dt);
            _abilities.Tick(dt);
            _events.AdvanceMinutes(dt * minutesPerSecond);

            // Player movement via New Input System
            var kb = Keyboard.current;
            if (kb != null && _playerMotor != null)
            {
                if (kb.hKey.wasPressedThisFrame) _showHud = !_showHud;
                if (kb.spaceKey.wasPressedThisFrame) _playerMotor.BufferJump();
                if (kb.cKey.wasPressedThisFrame) _playerMotor.SetCrouch(!_playerMotor.IsCrouching);
                if (kb.f5Key.wasPressedThisFrame) SaveNow();
                if (kb.f9Key.wasPressedThisFrame) LoadNow();

                Vector2 move = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;

                _playerMotor.TickMove(move, _cam != null ? _cam.transform : null, kb.leftShiftKey.isPressed, kb.leftCtrlKey.isPressed, dt);

                if (_cam != null)
                {
                    Vector3 desired = _playerMotor.transform.position + new Vector3(0f, 6.5f, -11.5f);
                    _cam.transform.position = Vector3.Lerp(_cam.transform.position, desired, dt * 6f);
                    _cam.transform.LookAt(_playerMotor.transform.position + Vector3.up * 1.4f);
                }

                // Update streaming & AI LOD sample
                _streaming.GatherRequests(_playerMotor.transform.position, _playerMotor.transform.forward * _playerMotor.PlanarSpeed, _streamBuf);
                float distToAnom = _anomalyOrb != null ? Vector3.Distance(_playerMotor.transform.position, _anomalyOrb.position) : 999f;
                _currentNpcTier = _aiLod.Evaluate(_currentNpcTier, distToAnom, false);
                if (distToAnom < 14f) _quest.CompleteObjective("obj.inspect_anomaly");
            }

            // Left-hand traffic loop
            for (int i = 0; i < _vehicles.Count; i++)
            {
                var item = _vehicles[i];
                float len = Mathf.Max(1f, Vector3.Distance(item.lane.Start, item.lane.End));
                float t = (item.t + (item.speed * dt) / len) % 1f;
                Vector3 pos = Vector3.Lerp(item.lane.Start, item.lane.End, t);
                pos.y = item.tr.localScale.y * 0.5f + 0.08f;
                item.tr.position = pos;
                Vector3 dir = (item.lane.End - item.lane.Start).normalized;
                if (dir.sqrMagnitude > 0.001f) item.tr.rotation = Quaternion.LookRotation(dir, Vector3.up);
                _vehicles[i] = (item.tr, item.lane, t, item.speed);
            }

            if (_anomalyOrb != null)
                _anomalyOrb.Rotate(0f, dt * 36f, 0f);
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

        private void OnGUI()
        {
            if (!_showHud) return;
            GUI.Box(new Rect(14, 14, 420, 128), "NH44 — Keshvara Vertical Slice (All Milestones Integrated)");
            int h = ((int)_clock.MinuteOfDay / 60) % 24;
            int m = (int)_clock.MinuteOfDay % 60;
            GUI.Label(new Rect(24, 38, 400, 22), $"{FictionalNamingRegistry.HighwayName} | {FictionalNamingRegistry.GetCityName(6)} | Day {_clock.Day} {h:00}:{m:00}");
            GUI.Label(new Rect(24, 58, 400, 22), $"Hero: {_heroIdentity.DisplayName} | Balance: {FictionalNamingRegistry.FormatCurrency(_economy.BalanceMc)} | Quest: {_quest.Status}");
            GUI.Label(new Rect(24, 78, 400, 22), $"Streaming chunks: {_streamBuf.Count} | AI LOD Tier: {(int)_currentNpcTier} | Events: {_events.ActiveEvents.Count}");
            GUI.Label(new Rect(24, 98, 400, 22), $"Controls: WASD Move · Shift Sprint · Space Jump · C Crouch · F5 Save · F9 Load · H HUD");
            GUI.Label(new Rect(24, 118, 400, 22), $"Status: {_lastStatus}");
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
