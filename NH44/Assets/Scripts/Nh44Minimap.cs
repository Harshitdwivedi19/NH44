using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NH44
{
    /// <summary>
    /// GTA 6-style bottom-left corner minimap radar + toggleable full-city map (M).
    /// Renders the exact CityLayoutData road grid, buildings, plazas, reservoir,
    /// live traffic blips, POIs, compass heading, and active waypoint line.
    /// </summary>
    public sealed class Nh44Minimap : MonoBehaviour
    {
        private CityLayoutData _layout;
        private Transform _player;
        private Transform _camera;
        private List<Transform> _trafficTransforms;
        private string _cityDisplayName = "Keshvara";
        private string _clockText = "17:00";
        private string _balanceText = "2,500 MC";
        private string _questText = "Visit Ember Chai Cart";
        private string _statusText = "";
        private string _promptText = "";
        private bool _visible = true;
        private bool _fullMapOpen;
        private bool _rotateWithCamera = true;

        private Texture2D _mapTex;
        private Texture2D _pixel;
        private Texture2D _whiteCircle;
        private const int MapRes = 512;

        private GUIStyle _labelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _pillStyle;
        private GUIStyle _centerStyle;

        public bool IsFullMapOpen => _fullMapOpen;
        public void SetVisible(bool visible) => _visible = visible;

        public void Initialize(CityLayoutData layout, Transform player, Transform cam, List<Transform> traffic, string cityName)
        {
            _layout = layout;
            _player = player;
            _camera = cam;
            _trafficTransforms = traffic;
            _cityDisplayName = cityName;
            _pixel = Texture2D.whiteTexture;
            BuildCircleTexture();
            BakeCityMapTexture();
        }

        public void SetTrackedTarget(Transform target) => _player = target;

        public void UpdateHudData(string clockText, string balanceText, string questText, string statusText, string promptText = "")
        {
            _clockText = clockText;
            _balanceText = balanceText;
            _questText = questText;
            _statusText = statusText;
            _promptText = promptText;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.mKey.wasPressedThisFrame) _fullMapOpen = !_fullMapOpen;
                if (kb.nKey.wasPressedThisFrame) _rotateWithCamera = !_rotateWithCamera;
            }
        }

        private void OnDestroy()
        {
            if (_mapTex != null) Destroy(_mapTex);
            if (_whiteCircle != null) Destroy(_whiteCircle);
        }

        private void BuildCircleTexture()
        {
            const int s = 32;
            _whiteCircle = new Texture2D(s, s, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = s * 0.5f - 1f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x + 0.5f - s * 0.5f;
                    float dy = y + 0.5f - s * 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    _whiteCircle.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            _whiteCircle.Apply();
        }

        private void BakeCityMapTexture()
        {
            if (_layout == null) return;
            _mapTex = new Texture2D(MapRes, MapRes, TextureFormat.RGB24, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            // GTA-inspired modern dark urban radar palette
            Color bg = new Color(0.085f, 0.105f, 0.125f);
            Color cityBlock = new Color(0.135f, 0.160f, 0.188f);
            Color building = new Color(0.215f, 0.245f, 0.285f);
            Color buildingRoofEdge = new Color(0.275f, 0.310f, 0.355f);
            Color road = new Color(0.32f, 0.35f, 0.39f);
            Color highway = new Color(0.46f, 0.49f, 0.53f);
            Color median = new Color(0.16f, 0.22f, 0.17f);
            Color plaza = new Color(0.19f, 0.23f, 0.20f);
            Color water = new Color(0.11f, 0.28f, 0.42f);

            var pixels = new Color[MapRes * MapRes];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;

            Rect wb = _layout.WorldBoundsXZ;

            // Subtle urban block fill inside city grid
            FillWorldRect(pixels, wb, new Rect(-110f, wb.yMin + 14f, 220f, wb.height - 28f), cityBlock);

            // Plazas & reservoir water
            foreach (var p in _layout.Plazas)
                FillWorldRect(pixels, wb, p.BoundsXZ, p.IsWater ? water : plaza);

            // Roads (cross streets, avenues, service roads, highway)
            foreach (var r in _layout.Roads)
            {
                Color c = r.Kind == RoadKind.Highway ? highway : road;
                FillWorldRect(pixels, wb, r.BoundsXZ, c);
            }
            // Highway median line
            FillWorldRect(pixels, wb, new Rect(-0.7f, wb.yMin, 1.4f, wb.height), median);

            // Building footprints with crisp top highlight edge
            foreach (var b in _layout.Buildings)
            {
                FillWorldRect(pixels, wb, b.BoundsXZ, buildingRoofEdge);
                var inner = new Rect(b.BoundsXZ.x + 0.6f, b.BoundsXZ.y + 0.6f, Mathf.Max(1f, b.BoundsXZ.width - 1.2f), Mathf.Max(1f, b.BoundsXZ.height - 1.2f));
                FillWorldRect(pixels, wb, inner, building);
            }

            _mapTex.SetPixels(pixels);
            _mapTex.Apply();
        }

        private void FillWorldRect(Color[] pixels, Rect wb, Rect worldRect, Color c)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt(((worldRect.xMin - wb.xMin) / wb.width) * MapRes), 0, MapRes - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(((worldRect.xMax - wb.xMin) / wb.width) * MapRes), 0, MapRes - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(((worldRect.yMin - wb.yMin) / wb.height) * MapRes), 0, MapRes - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(((worldRect.yMax - wb.yMin) / wb.height) * MapRes), 0, MapRes - 1);

            for (int y = y0; y <= y1; y++)
            {
                int row = y * MapRes;
                for (int x = x0; x <= x1; x++)
                    pixels[row + x] = c;
            }
        }

        private void EnsureStyles()
        {
            if (_labelStyle != null) return;
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.95f, 0.97f, 1f) }
            };
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.98f, 0.98f, 1f) }
            };
            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                normal = { textColor = new Color(0.75f, 0.82f, 0.90f) }
            };
            _pillStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleRight,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.95f, 0.97f, 1f) }
            };
            _centerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
        }

        private void OnGUI()
        {
            if (!_visible || _layout == null || _player == null || _mapTex == null) return;
            EnsureStyles();

            DrawTopRightStatus();

            if (_fullMapOpen)
                DrawFullMapOverlay();
            else
            {
                DrawCornerMinimap();
                DrawCenterPrompt();
            }
        }

        private void DrawCenterPrompt()
        {
            if (string.IsNullOrEmpty(_promptText)) return;
            float w = 290f;
            float h = 30f;
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height - 62f;
            DrawSolidRect(new Rect(x, y, w, h), new Color(0.04f, 0.06f, 0.09f, 0.84f));
            DrawBorder(new Rect(x, y, w, h), new Color(0.98f, 0.72f, 0.22f, 0.75f), 1.5f);
            GUI.Label(new Rect(x, y, w, h), _promptText, _centerStyle);
        }

        private void DrawTopRightStatus()
        {
            float w = 290f;
            float x = Screen.width - w - 18f;
            float y = 16f;
            DrawSolidRect(new Rect(x, y, w, 66f), new Color(0.05f, 0.07f, 0.10f, 0.72f));
            DrawSolidRect(new Rect(x, y, 3f, 66f), new Color(0.96f, 0.62f, 0.14f, 0.95f));
            GUI.Label(new Rect(x + 12f, y + 6f, w - 24f, 20f), $"{_clockText}   •   {_balanceText}", _pillStyle);
            GUI.Label(new Rect(x + 12f, y + 26f, w - 24f, 18f), _questText, new GUIStyle(_smallStyle) { alignment = TextAnchor.MiddleRight });
            if (!string.IsNullOrEmpty(_statusText))
                GUI.Label(new Rect(x + 12f, y + 44f, w - 24f, 16f), _statusText, new GUIStyle(_smallStyle) { alignment = TextAnchor.MiddleRight, normal = { textColor = new Color(0.55f, 0.85f, 0.98f) } });
        }

        private void DrawCornerMinimap()
        {
            const float mapW = 246f;
            const float mapH = 168f;
            const float margin = 18f;
            float x = margin;
            float y = Screen.height - mapH - margin - 26f;

            // Outer frame & translucent shadow
            DrawSolidRect(new Rect(x - 3f, y - 3f, mapW + 6f, mapH + 32f), new Color(0.02f, 0.03f, 0.05f, 0.82f));
            DrawBorder(new Rect(x - 1f, y - 1f, mapW + 2f, mapH + 2f), new Color(0.75f, 0.84f, 0.94f, 0.45f), 1.5f);

            Rect mapRect = new Rect(x, y, mapW, mapH);
            float worldSpanM = 132f; // GTA-style zoomed urban street view
            float worldSpanH = worldSpanM * (mapH / mapW);
            float pxPerMeter = mapW / worldSpanM;
            float camYawDeg = _camera != null ? _camera.eulerAngles.y : 0f;

            // Clip strictly inside mapRect using UV-cropped DrawTextureWithTexCoords (zero bleed!)
            DrawSolidRect(mapRect, new Color(0.07f, 0.09f, 0.11f, 1f));
            Rect wb = _layout.WorldBoundsXZ;
            float uCenter = (_player.position.x - wb.xMin) / wb.width;
            float vCenter = (_player.position.z - wb.yMin) / wb.height;
            float uHalf = (worldSpanM * 0.5f) / wb.width;
            float vHalf = (worldSpanH * 0.5f) / wb.height;
            Rect texCoords = new Rect(uCenter - uHalf, vCenter - vHalf, uHalf * 2f, vHalf * 2f);
            GUI.DrawTextureWithTexCoords(mapRect, _mapTex, texCoords);

            GUI.BeginGroup(mapRect);
            Vector2 localCenter = new Vector2(mapW * 0.5f, mapH * 0.5f);

            Vector2 ToLocal(Vector3 wp)
            {
                float dx = (wp.x - _player.position.x) * pxPerMeter;
                float dz = (wp.z - _player.position.z) * pxPerMeter;
                return localCenter + new Vector2(dx, -dz);
            }

            // Moving traffic blips
            if (_trafficTransforms != null)
            {
                Color blipCol = new Color(0.86f, 0.90f, 0.96f, 0.85f);
                for (int i = 0; i < _trafficTransforms.Count; i++)
                {
                    var tr = _trafficTransforms[i];
                    if (tr == null) continue;
                    Vector2 p = ToLocal(tr.position);
                    if (p.x >= 4f && p.x <= mapW - 4f && p.y >= 4f && p.y <= mapH - 4f)
                        DrawDot(p, 5f, blipCol);
                }
            }

            // Active objective GPS line + POIs
            for (int i = 0; i < _layout.Pois.Count; i++)
            {
                var poi = _layout.Pois[i];
                Vector2 p = ToLocal(poi.Position);
                Vector2 clamped = new Vector2(Mathf.Clamp(p.x, 9f, mapW - 9f), Mathf.Clamp(p.y, 9f, mapH - 9f));
                if (poi.IsObjective)
                {
                    DrawLine(localCenter, clamped, 2.4f, new Color(0.98f, 0.72f, 0.16f, 0.9f));
                    DrawDot(clamped, 11.5f, Color.black);
                    DrawDot(clamped, 8f, poi.Color);
                }
                else
                {
                    DrawDot(clamped, 9.5f, Color.black);
                    DrawDot(clamped, 6.5f, poi.Color);
                }
            }

            // Player directional chevron at center (rotates live with player/camera heading)
            float headingDeg = _rotateWithCamera ? camYawDeg : _player.eulerAngles.y;
            Matrix4x4 prevPlayer = GUI.matrix;
            GUIUtility.RotateAroundPivot(headingDeg, localCenter);
            DrawPlayerArrow(localCenter, 12f);
            GUI.matrix = prevPlayer;

            // Clean North badge at top-center
            Vector2 northPos = new Vector2(mapW - 14f, 14f);
            DrawDot(northPos, 17f, new Color(0.05f, 0.08f, 0.11f, 0.92f));
            GUI.Label(new Rect(northPos.x - 8f, northPos.y - 8f, 16f, 16f), "N", _centerStyle);

            GUI.EndGroup();

            // Street / district footer bar beneath radar
            string street = _layout.GetDistrictSubtitle(_player.position);
            GUI.Label(new Rect(x + 6f, y + mapH + 3f, mapW - 60f, 20f), $"{_cityDisplayName} • {street}", _smallStyle);
            GUI.Label(new Rect(x + mapW - 58f, y + mapH + 3f, 54f, 20f), "[M] Map", new GUIStyle(_smallStyle) { alignment = TextAnchor.MiddleRight, normal = { textColor = new Color(0.98f, 0.72f, 0.24f) } });
        }

        private void DrawFullMapOverlay()
        {
            DrawSolidRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.02f, 0.04f, 0.06f, 0.86f));
            float h = Mathf.Min(Screen.height - 96f, 640f);
            float w = h * (_layout.WorldBoundsXZ.width / _layout.WorldBoundsXZ.height);
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUI.Label(new Rect(r.x, r.y - 30f, r.width, 26f), $"{_cityDisplayName} — City Map   (Press M to close • N to toggle rotation)", _titleStyle);
            DrawBorder(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), new Color(0.75f, 0.84f, 0.94f, 0.55f), 2f);
            GUI.DrawTexture(r, _mapTex);

            Rect wb = _layout.WorldBoundsXZ;
            Vector2 WorldToOverlay(Vector3 wp)
            {
                float u = (wp.x - wb.xMin) / wb.width;
                float v = 1f - (wp.z - wb.yMin) / wb.height;
                return new Vector2(r.x + u * r.width, r.y + v * r.height);
            }

            foreach (var poi in _layout.Pois)
            {
                Vector2 p = WorldToOverlay(poi.Position);
                DrawDot(p, 12f, Color.black);
                DrawDot(p, 8.5f, poi.Color);
                GUI.Label(new Rect(p.x + 10f, p.y - 9f, 160f, 20f), poi.Label, _labelStyle);
            }

            Vector2 pp = WorldToOverlay(_player.position);
            DrawPlayerArrow(pp, 13f);
        }

        private void DrawPlayerArrow(Vector2 c, float size)
        {
            DrawDot(c, size * 1.15f, new Color(0.05f, 0.08f, 0.12f, 0.9f));
            DrawDot(c, size * 0.82f, Color.white);
            DrawSolidRect(new Rect(c.x - 2f, c.y - size * 0.9f, 4f, size * 0.85f), new Color(0.98f, 0.65f, 0.14f, 1f));
        }

        private void DrawDot(Vector2 center, float diameter, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - diameter * 0.5f, center.y - diameter * 0.5f, diameter, diameter), _whiteCircle);
            GUI.color = prev;
        }

        private void DrawSolidRect(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _pixel);
            GUI.color = prev;
        }

        private void DrawBorder(Rect rect, Color color, float t)
        {
            DrawSolidRect(new Rect(rect.x, rect.y, rect.width, t), color);
            DrawSolidRect(new Rect(rect.x, rect.yMax - t, rect.width, t), color);
            DrawSolidRect(new Rect(rect.x, rect.y, t, rect.height), color);
            DrawSolidRect(new Rect(rect.xMax - t, rect.y, t, rect.height), color);
        }

        private void DrawLine(Vector2 a, Vector2 b, float width, Color color)
        {
            Matrix4x4 prevM = GUI.matrix;
            Color prevC = GUI.color;
            GUI.color = color;
            Vector2 d = b - a;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(angle, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, d.magnitude, width), _pixel);
            GUI.matrix = prevM;
            GUI.color = prevC;
        }
    }
}
