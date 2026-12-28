using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace NH44
{
    /// <summary>
    /// Minimal uGUI HUD for NH44 Prototype 0.1 (no OnGUI, uses Palette single source of truth).
    /// Includes Corridor Economy, Arjun Sharma, and live Neural MLP + NLOD inspector.
    /// </summary>
    public class Nh44Hud : MonoBehaviour
    {
        private const float HudRefreshInterval = 0.1f;

        private Nh44WorldController _world;
        private Text _headerText;
        private Text _statsText;
        private Text _arjunText;
        private Text _neuralText;
        private Text _pauseLabel;
        private Text _itLabel;
        private Text _recLabel;
        private bool _itPark;
        private bool _recession;
        private float _nextRefreshTime;

        private void Start()
        {
            _world = GetComponent<Nh44WorldController>();
            EnsureEventSystem();
            BuildCanvas();
            RefreshHud();
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("NH44_HUD_Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            canvasGo.AddComponent<GraphicRaycaster>();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Top bar (48px)
            var top = MakePanel(canvasGo.transform, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -48), new Vector2(0, 0), Palette.HudBg);
            _headerText = MakeText(top.transform, font, "NH44 Living World — Loading...", 15, Palette.HudText, TextAnchor.MiddleLeft, new Vector2(16, 0), new Vector2(-16, -48));

            // Right inspector card (284px x 640px at 1280x720)
            var side = MakePanel(canvasGo.transform, "SidePanel", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-300, 16), new Vector2(-16, -64), Palette.HudBg);
            _statsText = MakeText(side.transform, font, "", 12, Palette.HudText, TextAnchor.UpperLeft, new Vector2(14, -10), new Vector2(-14, -142));
            _arjunText = MakeText(side.transform, font, "", 12, Palette.ArjunGold, TextAnchor.UpperLeft, new Vector2(14, -148), new Vector2(-14, -256));
            _neuralText = MakeText(side.transform, font, "", 12, Palette.SkyCool, TextAnchor.UpperLeft, new Vector2(14, -262), new Vector2(-14, -384));

            // Playback controls
            MakeButton(side.transform, font, "Pause", new Vector2(14, -392), new Vector2(124, 28), () =>
            {
                _world.TogglePause();
                _pauseLabel.text = _world.IsPaused ? "Resume" : "Pause";
                RefreshHud();
            }, out _pauseLabel);
            MakeButton(side.transform, font, "Reset", new Vector2(148, -392), new Vector2(122, 28), () =>
            {
                _world.ResetSim();
                _itPark = false;
                _recession = false;
                _itLabel.text = "AI Lab: Karnal IT Park (Off)";
                _recLabel.text = "AI Lab: Recession (Off)";
                RefreshHud();
            }, out _);

            // Speed controls
            MakeButton(side.transform, font, "1x", new Vector2(14, -426), new Vector2(82, 26), () => _world.SetSpeedMultiplier(0.5f), out _);
            MakeButton(side.transform, font, "4x", new Vector2(101, -426), new Vector2(82, 26), () => _world.SetSpeedMultiplier(1.0f), out _);
            MakeButton(side.transform, font, "16x", new Vector2(188, -426), new Vector2(82, 26), () => _world.SetSpeedMultiplier(4.0f), out _);

            // Camera presets
            MakeButton(side.transform, font, "Karnal", new Vector2(14, -458), new Vector2(82, 28), () => _world.ApplyCameraPreset(0), out _);
            MakeButton(side.transform, font, "Full NH-44", new Vector2(101, -458), new Vector2(82, 28), () => _world.ApplyCameraPreset(1), out _);
            MakeButton(side.transform, font, "Arjun", new Vector2(188, -458), new Vector2(82, 28), () => _world.ApplyCameraPreset(2), out _);

            // Economic policy toggles
            MakeButton(side.transform, font, "AI Lab: Karnal IT Park (Off)", new Vector2(14, -494), new Vector2(256, 28), () =>
            {
                _itPark = !_itPark;
                _world.SetKarnalItPark(_itPark);
                _itLabel.text = _itPark ? "AI Lab: Karnal IT Park (ON)" : "AI Lab: Karnal IT Park (Off)";
                RefreshHud();
            }, out _itLabel);

            MakeButton(side.transform, font, "AI Lab: Recession (Off)", new Vector2(14, -526), new Vector2(256, 28), () =>
            {
                _recession = !_recession;
                _world.SetRecession(_recession);
                _recLabel.text = _recession ? "AI Lab: Recession (ON)" : "AI Lab: Recession (Off)";
                RefreshHud();
            }, out _recLabel);

            // Neural MLP stimulus presets (AI Lab)
            MakeButton(side.transform, font, "MLP: Live", new Vector2(14, -562), new Vector2(82, 28), () => { _world.SetNeuralPreset("live"); RefreshHud(); }, out _);
            MakeButton(side.transform, font, "MLP: Threat", new Vector2(101, -562), new Vector2(82, 28), () => { _world.SetNeuralPreset("threat"); RefreshHud(); }, out _);
            MakeButton(side.transform, font, "MLP: Anomaly", new Vector2(188, -562), new Vector2(82, 28), () => { _world.SetNeuralPreset("anomaly"); RefreshHud(); }, out _);
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextRefreshTime) return;
            _nextRefreshTime = Time.unscaledTime + HudRefreshInterval;
            RefreshHud();
        }

        private void RefreshHud()
        {
            if (_world == null) return;
            if (!_world.NativeReady)
            {
                _headerText.text = "NH44 Living World — Native plugin unavailable";
                _statsText.text = $"ERROR\n{_world.NativeError}\n\nBuild nh44_sim from nh44-sim/ and copy nh44_sim.dll (Win) or libnh44_sim.dylib (macOS) into Assets/Plugins/.";
                _arjunText.text = "";
                _neuralText.text = "";
                return;
            }
            if (_world.Npcs == null || _world.Npcs.Length == 0) return;

            var s = _world.Summary;
            int h = ((int)_world.MinuteOfDay / 60) % 24;
            int m = (int)_world.MinuteOfDay % 60;
            string weatherTag = "";
            if (_world.WorldExportsReady)
            {
                uint wid = _world.Atmosphere.weather_id;
                string wName = wid < Nh44Native.WeatherNames.Length ? Nh44Native.WeatherNames[wid] : "Clear";
                weatherTag = $"   |   {wName} {_world.Atmosphere.ambient_temp_c:F0}C   |   Traffic {_world.Atmosphere.traffic_density * 100f:F0}%";
            }
            _headerText.text = $"NH44   |   Day {_world.Day}, {h:00}:{m:00}{weatherTag}   |   Tick {_world.LastTickMs:F3} ms   |   MLP {_world.LastNeuralInferUs:F1} us";

            _statsText.text =
                $"CORRIDOR ECONOMY\n" +
                $"Population: {s.npc_count:N0}   Employed: {s.employed_count:N0}\n" +
                $"Commuting: {s.commuting_count:N0}   Cars: {s.car_owners:N0}\n" +
                $"Karnal res: {s.karnal_residents:N0}   work: {s.karnal_workers:N0}\n" +
                $"Avg happiness: {s.avg_happiness:F1}%\n" +
                $"Avg bank: INR {s.avg_bank_balance_inr:N0}";

            var a = _world.Npcs[0];
            string act = a.activity < Nh44WorldController.ActivityNames.Length ? Nh44WorldController.ActivityNames[a.activity] : "Unknown";
            string home = a.home_city < Nh44WorldController.CityNames.Length ? Nh44WorldController.CityNames[a.home_city] : "?";
            string work = a.work_city < Nh44WorldController.CityNames.Length ? Nh44WorldController.CityNames[a.work_city] : "?";
            string nearLine = _world.WorldExportsReady ? $"\nNear: {_world.NearestLandmarkName} ({_world.NearestLandmarkDistM:F0}m)" : "";
            _arjunText.text =
                $"ARJUN SHARMA (DEMO NPC)\n" +
                $"Route: {home} -> {work}\n" +
                $"Activity: {act}\n" +
                $"Salary: INR {a.monthly_salary_inr:N0}  Rent: {a.monthly_rent_inr:N0}\n" +
                $"Bank: INR {a.bank_balance_inr:N0}\n" +
                $"Happiness: {a.happiness:F1}%  Energy: {a.energy:F0}%{nearLine}";

            _neuralText.text = FormatNeuralSummary();
        }

        private string FormatNeuralSummary()
        {
            var probs = _world.NeuralProbs;
            string top1 = "-", top2 = "-", top3 = "-";
            if (probs != null && probs.Length == Nh44Native.NeuralOutputSize)
            {
                int i1 = -1, i2 = -1, i3 = -1;
                float p1 = -1f, p2 = -1f, p3 = -1f;
                for (int i = 0; i < probs.Length; i++)
                {
                    float p = probs[i];
                    if (p > p1) { i3 = i2; p3 = p2; i2 = i1; p2 = p1; i1 = i; p1 = p; }
                    else if (p > p2) { i3 = i2; p3 = p2; i2 = i; p2 = p; }
                    else if (p > p3) { i3 = i; p3 = p; }
                }
                if (i1 >= 0) top1 = $"{Nh44Native.NeuralActionNames[i1]} ({p1 * 100f:F1}%)";
                if (i2 >= 0) top2 = $"{Nh44Native.NeuralActionNames[i2]} ({p2 * 100f:F1}%)";
                if (i3 >= 0) top3 = $"{Nh44Native.NeuralActionNames[i3]} ({p3 * 100f:F1}%)";
            }

            string overrideTag = _world.LabImportant ? " [OVR]" : "";
            return
                $"NEURAL MLP ({_world.NeuralParamCount:N0}p) | {_world.NeuralPresetName}\n" +
                $"Weights: {_world.NeuralWeightsSource}\n" +
                $"NLOD: Tier {_world.ArjunNlodTier}{overrideTag} ({_world.ArjunCameraDistance:F0}m)\n" +
                $"1. {top1}\n" +
                $"2. {top2}\n" +
                $"3. {top3}";
        }

        private static GameObject MakePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return go;
        }

        private static Text MakeText(Transform parent, Font font, string content, int size, Color color, TextAnchor align, Vector2 topLeft, Vector2 bottomRight)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = align;
            txt.text = content;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.offsetMin = new Vector2(topLeft.x, bottomRight.y);
            rt.offsetMax = new Vector2(bottomRight.x, topLeft.y);
            return txt;
        }

        private static Button MakeButton(Transform parent, Font font, string label, Vector2 topLeft, Vector2 size, UnityEngine.Events.UnityAction onClick, out Text labelText)
        {
            var go = new GameObject($"Btn_{label}");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = Palette.AccentOchre;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = topLeft;
            rt.sizeDelta = size;

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(go.transform, false);
            var txt = txtGo.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = 12;
            txt.fontStyle = FontStyle.Bold;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = label;
            var trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            labelText = txt;
            return btn;
        }
    }
}
