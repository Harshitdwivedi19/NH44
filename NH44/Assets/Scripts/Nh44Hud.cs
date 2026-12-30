using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace NH44
{
    /// <summary>
    /// Sleek, frosted-dark, non-clipping cinematic HUD for NH44 Prototype 0.1.
    /// Top-left status pill, compact top-right telemetry card, and single-row bottom dock.
    /// Press H to hide/show the HUD for unobstructed cinematic camera shots.
    /// </summary>
    public class Nh44Hud : MonoBehaviour
    {
        private const float HudRefreshInterval = 0.1f;

        private Nh44WorldController _world;
        private GameObject _hudRoot;
        private Text _headerText;
        private Text _statsText;
        private Text _arjunText;
        private Text _neuralText;
        private Text _pauseLabel;
        private Image _itBg;
        private Image _recBg;
        private Image _pauseBg;
        private bool _itPark;
        private bool _recession;
        private bool _hudVisible = true;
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
            if (FindAnyObjectByType<EventSystem>() != null) return;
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
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _hudRoot = new GameObject("HUD_Root");
            _hudRoot.transform.SetParent(canvasGo.transform, false);
            var rootRt = _hudRoot.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // Top-left compact translucent status pill
            var top = MakeBorderedPanel(_hudRoot.transform, "StatusPill", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -12), new Vector2(610, 32), Palette.HudBg);
            _headerText = MakeText(top.transform, font, "NH44 — Loading...", 12, Palette.HudText, TextAnchor.MiddleLeft, new Vector2(12, 0), new Vector2(-12, 0));

            // Top-right compact telemetry card (fits cleanly on short aspect ratios)
            var side = MakeBorderedPanel(_hudRoot.transform, "TelemetryCard", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -12), new Vector2(246, 266), Palette.HudBg);
            _statsText = MakeText(side.transform, font, "", 11, Palette.HudText, TextAnchor.UpperLeft, new Vector2(11, -9), new Vector2(-11, -94));
            _arjunText = MakeText(side.transform, font, "", 11, Palette.ArjunGold, TextAnchor.UpperLeft, new Vector2(11, -96), new Vector2(-11, -178));
            _neuralText = MakeText(side.transform, font, "", 11, Palette.HudCyan, TextAnchor.UpperLeft, new Vector2(11, -182), new Vector2(-11, -258));

            // Bottom-center single-row sleek command dock (never clips vertically)
            var dock = MakeBorderedPanel(_hudRoot.transform, "CommandDock", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(788f, 36f), Palette.HudBg);
            float x = 8f;
            const float y = -5f;
            const float h = 26f;

            MakeDockButton(dock.transform, font, "Pause", x, y, 56f, h, () =>
            {
                _world.TogglePause();
                _pauseLabel.text = _world.IsPaused ? "Play" : "Pause";
                _pauseBg.color = _world.IsPaused ? Palette.HudActive : Palette.HudRaised;
                RefreshHud();
            }, out _pauseLabel, out _pauseBg);
            x += 60f;

            MakeDockButton(dock.transform, font, "1x", x, y, 32f, h, () => _world.SetSpeedMultiplier(0.5f), out _, out _); x += 35f;
            MakeDockButton(dock.transform, font, "4x", x, y, 32f, h, () => _world.SetSpeedMultiplier(1.0f), out _, out _); x += 35f;
            MakeDockButton(dock.transform, font, "16x", x, y, 36f, h, () => _world.SetSpeedMultiplier(4.0f), out _, out _); x += 40f;
            MakeDockButton(dock.transform, font, "Reset", x, y, 48f, h, () =>
            {
                _world.ResetSim();
                _itPark = false;
                _recession = false;
                _itBg.color = Palette.HudRaised;
                _recBg.color = Palette.HudRaised;
                RefreshHud();
            }, out _, out _);
            x += 58f;

            MakeDivider(dock.transform, x - 5f, y, h);
            MakeDockButton(dock.transform, font, "Keshvara", x, y, 60f, h, () => _world.ApplyCameraPreset(0), out _, out _); x += 63f;
            MakeDockButton(dock.transform, font, "Highway", x, y, 56f, h, () => _world.ApplyCameraPreset(1), out _, out _); x += 59f;
            MakeDockButton(dock.transform, font, "Corridor", x, y, 58f, h, () => _world.ApplyCameraPreset(2), out _, out _); x += 61f;
            MakeDockButton(dock.transform, font, "Hero", x, y, 44f, h, () => _world.ApplyCameraPreset(3), out _, out _); x += 54f;

            MakeDivider(dock.transform, x - 5f, y, h);
            MakeDockButton(dock.transform, font, "Tech Park", x, y, 64f, h, () =>
            {
                _itPark = !_itPark;
                _world.SetKarnalItPark(_itPark);
                _itBg.color = _itPark ? Palette.HudActive : Palette.HudRaised;
                RefreshHud();
            }, out _, out _itBg);
            x += 61f;

            MakeDockButton(dock.transform, font, "Recession", x, y, 70f, h, () =>
            {
                _recession = !_recession;
                _world.SetRecession(_recession);
                _recBg.color = _recession ? Palette.MarketTerracotta : Palette.HudRaised;
                RefreshHud();
            }, out _, out _recBg);
            x += 80f;

            MakeDivider(dock.transform, x - 5f, y, h);
            MakeDockButton(dock.transform, font, "Live", x, y, 42f, h, () => { _world.SetNeuralPreset("live"); RefreshHud(); }, out _, out _); x += 45f;
            MakeDockButton(dock.transform, font, "Threat", x, y, 52f, h, () => { _world.SetNeuralPreset("threat"); RefreshHud(); }, out _, out _); x += 55f;
            MakeDockButton(dock.transform, font, "Anomaly", x, y, 62f, h, () => { _world.SetNeuralPreset("anomaly"); RefreshHud(); }, out _, out _);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame)
            {
                _hudVisible = !_hudVisible;
                if (_hudRoot != null) _hudRoot.SetActive(_hudVisible);
            }

            if (!_hudVisible || Time.unscaledTime < _nextRefreshTime) return;
            _nextRefreshTime = Time.unscaledTime + HudRefreshInterval;
            RefreshHud();
        }

        private void RefreshHud()
        {
            if (_world == null) return;
            if (!_world.NativeReady)
            {
                _headerText.text = "NH44 — Native plugin unavailable";
                _statsText.text = $"ERROR\n{_world.NativeError}\n\nCopy nh44_sim.dll (Win) or libnh44_sim.dylib (macOS) into Assets/Plugins/.";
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
                weatherTag = $"  ·  {wName} {_world.Atmosphere.ambient_temp_c:F0}°C  ·  Traffic {_world.Atmosphere.traffic_density * 100f:F0}%";
            }
            _headerText.text = $"{FictionalNamingRegistry.HighwayName}  ·  Day {_world.Day}, {h:00}:{m:00}{weatherTag}  ·  {_world.LastTickMs:F3} ms  ·  MLP {_world.LastNeuralInferUs:F1} µs  [H: HUD]";

            _statsText.text =
                $"CORRIDOR ECONOMY\n" +
                $"Pop: {s.npc_count:N0}   Emp: {s.employed_count:N0}   Cars: {s.car_owners:N0}\n" +
                $"Moving: {s.commuting_count:N0}   {FictionalNamingRegistry.GetCityName(6)}: {s.karnal_residents:N0}/{s.karnal_workers:N0}\n" +
                $"Happy: {s.avg_happiness:F1}%   Bank: {FictionalNamingRegistry.FormatCurrency(s.avg_bank_balance_inr)}";

            var a = _world.Npcs[0];
            string act = a.activity < Nh44WorldController.ActivityNames.Length ? Nh44WorldController.ActivityNames[a.activity] : "Unknown";
            string home = FictionalNamingRegistry.GetCityName(a.home_city);
            string work = FictionalNamingRegistry.GetCityName(a.work_city);
            string nearLine = _world.WorldExportsReady ? $"\nNear: {_world.NearestLandmarkName} ({_world.NearestLandmarkDistM:F0}m)" : "";
            _arjunText.text =
                $"{FictionalNamingRegistry.ProtagonistName.ToUpperInvariant()}  ({home} → {work})\n" +
                $"State: {act}   Happy: {a.happiness:F0}%\n" +
                $"{FictionalNamingRegistry.FormatCurrency(a.monthly_salary_inr)}/mo · Bank {FictionalNamingRegistry.FormatCurrency(a.bank_balance_inr)}{nearLine}";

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
                if (i1 >= 0) top1 = $"{Nh44Native.NeuralActionNames[i1]} {p1 * 100f:F0}%";
                if (i2 >= 0) top2 = $"{Nh44Native.NeuralActionNames[i2]} {p2 * 100f:F0}%";
                if (i3 >= 0) top3 = $"{Nh44Native.NeuralActionNames[i3]} {p3 * 100f:F0}%";
            }

            string ovr = _world.LabImportant ? " [OVR]" : "";
            return
                $"NEURAL MLP · {_world.NeuralParamCount:N0}p · {_world.NeuralPresetName}\n" +
                $"NLOD Tier {_world.ArjunNlodTier}{ovr} ({_world.ArjunCameraDistance:F0}m) · {_world.NeuralWeightsSource}\n" +
                $"1. {top1}  2. {top2}  3. {top3}";
        }

        private static GameObject MakeBorderedPanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, Color fill)
        {
            var border = new GameObject(name);
            border.transform.SetParent(parent, false);
            var bImg = border.AddComponent<Image>();
            bImg.color = Palette.HudBorder;
            var brt = border.GetComponent<RectTransform>();
            brt.anchorMin = anchorMin;
            brt.anchorMax = anchorMax;
            brt.pivot = pivot;
            brt.anchoredPosition = anchoredPos;
            brt.sizeDelta = size;

            var inner = new GameObject("Inner");
            inner.transform.SetParent(border.transform, false);
            var iImg = inner.AddComponent<Image>();
            iImg.color = fill;
            var irt = inner.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(1f, 1f);
            irt.offsetMax = new Vector2(-1f, -1f);
            return inner;
        }

        private static void MakeDivider(Transform parent, float x, float topY, float height)
        {
            var go = new GameObject("Div");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = Palette.HudBorder;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, topY - 3f);
            rt.sizeDelta = new Vector2(1f, height - 6f);
        }

        private static Text MakeText(Transform parent, Font font, string content, int size, Color color, TextAnchor align, Vector2 topLeft, Vector2 bottomRight)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.lineSpacing = 1.18f;
            txt.color = color;
            txt.alignment = align;
            txt.text = content;
            var rt = go.GetComponent<RectTransform>();
            if (align == TextAnchor.MiddleLeft)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(topLeft.x, 0f);
                rt.offsetMax = new Vector2(bottomRight.x, 0f);
            }
            else
            {
                rt.anchorMin = new Vector2(0, 1);
                rt.anchorMax = new Vector2(1, 1);
                rt.offsetMin = new Vector2(topLeft.x, bottomRight.y);
                rt.offsetMax = new Vector2(bottomRight.x, topLeft.y);
            }
            return txt;
        }

        private static Button MakeDockButton(Transform parent, Font font, string label, float x, float topY, float width, float height, UnityEngine.Events.UnityAction onClick, out Text labelText, out Image bgImage)
        {
            var go = new GameObject($"Btn_{label}");
            go.transform.SetParent(parent, false);
            bgImage = go.AddComponent<Image>();
            bgImage.color = Palette.HudRaised;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, topY);
            rt.sizeDelta = new Vector2(width, height);

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(go.transform, false);
            var txt = txtGo.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = 11;
            txt.fontStyle = FontStyle.Bold;
            txt.color = Palette.HudText;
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
