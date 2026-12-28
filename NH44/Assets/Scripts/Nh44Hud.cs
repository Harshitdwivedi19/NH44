using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace NH44
{
    /// <summary>
    /// Minimal uGUI HUD for NH44 Prototype 0.1 (no OnGUI, uses Palette single source of truth).
    /// </summary>
    public class Nh44Hud : MonoBehaviour
    {
        private Nh44WorldController _world;
        private Text _headerText;
        private Text _statsText;
        private Text _arjunText;
        private Button _pauseBtn;
        private bool _itPark;
        private bool _recession;

        private void Start()
        {
            _world = GetComponent<Nh44WorldController>();
            EnsureEventSystem();
            BuildCanvas();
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

            // Top bar
            var top = MakePanel(canvasGo.transform, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -48), new Vector2(0, 0), Palette.HudBg);
            _headerText = MakeText(top.transform, font, "NH44 Living World — Loading...", 16, Palette.HudText, TextAnchor.MiddleLeft, new Vector2(16, 0), new Vector2(-16, 0));

            // Right inspector card
            var side = MakePanel(canvasGo.transform, "SidePanel", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-300, 16), new Vector2(-16, -64), Palette.HudBg);
            _statsText = MakeText(side.transform, font, "", 13, Palette.HudText, TextAnchor.UpperLeft, new Vector2(14, -14), new Vector2(-14, -170));
            _arjunText = MakeText(side.transform, font, "", 13, Palette.ArjunGold, TextAnchor.UpperLeft, new Vector2(14, -190), new Vector2(-14, -330));

            // Action buttons
            _pauseBtn = MakeButton(side.transform, font, "Pause", new Vector2(14, -350), new Vector2(124, 34), () =>
            {
                _world.TogglePause();
                _pauseBtn.GetComponentInChildren<Text>().text = _world.IsPaused ? "Resume" : "Pause";
            });
            MakeButton(side.transform, font, "Reset", new Vector2(148, -350), new Vector2(122, 34), () => _world.ResetSim());

            MakeButton(side.transform, font, "Karnal View", new Vector2(14, -396), new Vector2(124, 34), () => _world.ApplyCameraPreset(0));
            MakeButton(side.transform, font, "Full NH-44", new Vector2(148, -396), new Vector2(122, 34), () => _world.ApplyCameraPreset(1));

            MakeButton(side.transform, font, "Follow Arjun", new Vector2(14, -442), new Vector2(256, 34), () => _world.ApplyCameraPreset(2));

            Button itBtn = null;
            itBtn = MakeButton(side.transform, font, "AI Lab: Karnal IT Park (Off)", new Vector2(14, -496), new Vector2(256, 34), () =>
            {
                _itPark = !_itPark;
                _world.SetKarnalItPark(_itPark);
                itBtn.GetComponentInChildren<Text>().text = _itPark ? "AI Lab: Karnal IT Park (ON)" : "AI Lab: Karnal IT Park (Off)";
            });

            Button recBtn = null;
            recBtn = MakeButton(side.transform, font, "AI Lab: Recession (Off)", new Vector2(14, -540), new Vector2(256, 34), () =>
            {
                _recession = !_recession;
                _world.SetRecession(_recession);
                recBtn.GetComponentInChildren<Text>().text = _recession ? "AI Lab: Recession (ON)" : "AI Lab: Recession (Off)";
            });
        }

        private void Update()
        {
            if (_world == null || _world.Npcs == null) return;
            var s = _world.Summary;
            int h = ((int)_world.MinuteOfDay / 60) % 24;
            int m = (int)_world.MinuteOfDay % 60;
            _headerText.text = $"NH44 Living World   |   Day {_world.Day}, {h:00}:{m:00}   |   Blood tick: {_world.LastTickMs:F3} ms (ABI v{_world.AbiVersion})";

            _statsText.text =
                $"CORRIDOR ECONOMY\n" +
                $"Population: {s.npc_count:N0}\n" +
                $"Employed: {s.employed_count:N0}\n" +
                $"Commuting: {s.commuting_count:N0}\n" +
                $"Car owners: {s.car_owners:N0}\n" +
                $"Karnal residents: {s.karnal_residents:N0}\n" +
                $"Karnal workers: {s.karnal_workers:N0}\n" +
                $"Avg happiness: {s.avg_happiness:F1}%\n" +
                $"Avg bank: INR {s.avg_bank_balance_inr:N0}";

            var a = _world.Npcs[0];
            string act = a.activity < Nh44WorldController.ActivityNames.Length ? Nh44WorldController.ActivityNames[a.activity] : "Unknown";
            string home = a.home_city < Nh44WorldController.CityNames.Length ? Nh44WorldController.CityNames[a.home_city] : "?";
            string work = a.work_city < Nh44WorldController.CityNames.Length ? Nh44WorldController.CityNames[a.work_city] : "?";
            _arjunText.text =
                $"ARJUN SHARMA (DEMO NPC)\n" +
                $"Route: {home} -> {work}\n" +
                $"Activity: {act}\n" +
                $"Salary: INR {a.monthly_salary_inr:N0}/mo\n" +
                $"Bank: INR {a.bank_balance_inr:N0}\n" +
                $"Rent: INR {a.monthly_rent_inr:N0}/mo\n" +
                $"Happiness: {a.happiness:F1}%";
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

        private static Button MakeButton(Transform parent, Font font, string label, Vector2 topLeft, Vector2 size, UnityEngine.Events.UnityAction onClick)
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
            txt.fontSize = 13;
            txt.fontStyle = FontStyle.Bold;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = label;
            var trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            return btn;
        }
    }
}
