using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace NH44
{
    /// <summary>
    /// Prototype 0.1 host driving the NH-44 corridor world and autonomous NPCs from Blood nh44_sim.dll.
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
        public uint AbiVersion { get; private set; }
        public bool IsPaused => paused;

        private Transform[] _npcVisuals;
        private Renderer[] _npcRenderers;
        private MaterialPropertyBlock _mpb;
        private bool _bloodEntered;
        private Transform _worldRoot;
        private Camera _mainCam;
        private int _cameraMode; // 0 = Karnal focus, 1 = Full corridor, 2 = Follow Arjun

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _mainCam = Camera.main;
            BuildEnvironment();
            InitSimulation();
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

            // Compressed NH-44 highway asphalt ribbon
            var highway = GameObject.CreatePrimitive(PrimitiveType.Cube);
            highway.name = "NH44_Highway";
            highway.transform.SetParent(_worldRoot);
            highway.transform.position = new Vector3(0f, 0.05f, 700f);
            highway.transform.localScale = new Vector3(14f, 0.1f, 1680f);
            highway.GetComponent<Renderer>().sharedMaterial = Palette.MakeLitMaterial("M_Tarmac", Palette.Tarmac, 0.25f);

            var sandstoneMat = Palette.MakeLitMaterial("M_Sandstone", Palette.Sandstone, 0.2f);
            var concreteMat = Palette.MakeLitMaterial("M_Concrete", Palette.Concrete, 0.22f);
            var greenMat = Palette.MakeLitMaterial("M_HighwayGreen", Palette.HighwayGreen, 0.2f);
            var ochreMat = Palette.MakeLitMaterial("M_AccentOchre", Palette.AccentOchre, 0.35f);

            for (uint c = 0; c < CityNames.Length; c++)
            {
                float x = Nh44Native.nh44_city_coord_x(c);
                float z = Nh44Native.nh44_city_coord_z(c);
                bool isKarnal = c == 6;

                var cityGo = new GameObject($"City_{CityNames[c]}");
                cityGo.transform.SetParent(_worldRoot);
                cityGo.transform.position = new Vector3(x, 0f, z);

                // City concrete pad
                var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pad.name = "Pad";
                pad.transform.SetParent(cityGo.transform, false);
                pad.transform.position = new Vector3(x, 0.08f, z);
                float radius = isKarnal ? 68f : 42f;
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
        }

        private void InitSimulation()
        {
            if (!_bloodEntered)
            {
                Nh44Native.blood_thread_enter();
                _bloodEntered = true;
            }
            AbiVersion = Nh44Native.nh44_abi_version();
            Nh44Native.nh44_default_policy(out Policy);
            Npcs = new NpcState[npcCount];
            Nh44Native.nh44_init_npcs(Npcs, (System.UIntPtr)npcCount, 42UL);
            Day = 1;
            MinuteOfDay = 495.0f;
            Summary = Nh44Native.nh44_step_npcs(Npcs, (System.UIntPtr)npcCount, ref Policy, Day, (uint)MinuteOfDay, 0.5f);

            SpawnNpcVisuals();
            ApplyCameraPreset(0);
            Debug.Log($"[NH44] Blood simulation ready: ABI v{AbiVersion}, {npcCount} NPCs.");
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
            var arjunMat = Palette.MakeLitMaterial("M_ArjunGold", Palette.ArjunGold, 0.5f);

            _npcVisuals = new Transform[npcCount];
            _npcRenderers = new Renderer[npcCount];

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
            }
            SyncVisuals();
        }

        private void Update()
        {
            if (!paused && Npcs != null)
            {
                float dtMin = Time.deltaTime * minutesPerSecond;
                MinuteOfDay += dtMin;
                if (MinuteOfDay >= 1440.0f)
                {
                    MinuteOfDay -= 1440.0f;
                    Day += 1;
                    Nh44Native.nh44_step_npcs(Npcs, (System.UIntPtr)npcCount, ref Policy, Day, 0, 1.0f);
                }

                var sw = Stopwatch.StartNew();
                Summary = Nh44Native.nh44_step_npcs(Npcs, (System.UIntPtr)npcCount, ref Policy, Day, (uint)MinuteOfDay, dtMin);
                sw.Stop();
                LastTickMs = sw.Elapsed.TotalMilliseconds;
                SyncVisuals();
            }

            if (_cameraMode == 2 && _mainCam != null && Npcs != null && Npcs.Length > 0)
            {
                var arjunPos = new Vector3(Npcs[0].pos_x, 0f, Npcs[0].pos_z);
                _mainCam.transform.position = Vector3.Lerp(_mainCam.transform.position, arjunPos + new Vector3(-35f, 38f, -45f), Time.deltaTime * 4f);
                _mainCam.transform.LookAt(arjunPos);
            }
        }

        private void SyncVisuals()
        {
            for (int i = 0; i < npcCount; i++)
            {
                var n = Npcs[i];
                _npcVisuals[i].position = new Vector3(n.pos_x, i == 0 ? 3.2f : 1.7f, n.pos_z);
                if (i != 0)
                {
                    _mpb.SetColor("_BaseColor", Palette.ActivityColor(n.activity));
                    _npcRenderers[i].SetPropertyBlock(_mpb);
                }
            }
        }

        public void TogglePause() => paused = !paused;
        public void SetKarnalItPark(bool enabled) => Policy.karnal_it_park = enabled ? 1u : 0u;
        public void SetRecession(bool enabled) => Policy.recession_active = enabled ? 1u : 0u;
        public void SetSpeedMultiplier(float mult) => minutesPerSecond = 8.0f * mult;
        public void ResetSim() => InitSimulation();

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
                Nh44Native.blood_thread_leave();
                _bloodEntered = false;
            }
        }
    }
}
