using UnityEngine;

namespace NH44
{
    /// <summary>
    /// Single source of truth for NH44 Prototype 0.1 colors and URP materials.
    /// North Indian highway daylight palette: tarmac, sandstone, mustard fields, highway green, ochre.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Tarmac = Hex("#262C34");
        public static readonly Color Concrete = Hex("#C9C1B3");
        public static readonly Color FieldMustard = Hex("#7E8F3E");
        public static readonly Color Sandstone = Hex("#C97A4A");
        public static readonly Color HighwayGreen = Hex("#1E6B45");
        public static readonly Color ShadowSlate = Hex("#4B5B6E");
        public static readonly Color AccentOchre = Hex("#D97706");
        public static readonly Color WorkBlue = Hex("#2B7BB9");
        public static readonly Color LeisureGreen = Hex("#2E8B57");
        public static readonly Color MarketTerracotta = Hex("#C94A2A");
        public static readonly Color RestSlate = Hex("#5A6675");
        public static readonly Color ArjunGold = Hex("#F2C94C");
        public static readonly Color SunWarm = Hex("#FFE8C8");
        public static readonly Color SkyCool = Hex("#8BB4D9");
        public static readonly Color EquatorWarm = Hex("#D9CDB8");
        public static readonly Color GroundBounce = Hex("#4A4535");
        public static readonly Color HudBg = new Color(0.055f, 0.075f, 0.095f, 0.92f);
        public static readonly Color HudBorder = Hex("#283444");
        public static readonly Color HudText = Hex("#EEF2F6");
        public static readonly Color HudMuted = Hex("#9AA8B8");
        public static readonly Color AnomalyViolet = Hex("#9333EA");
        public static readonly Color ItGlassBlue = Hex("#3B82F6");
        public static readonly Color TollSilver = Hex("#D8DEE6");
        public static readonly Color DhabaAmber = Hex("#F59E0B");
        public static readonly Color NightSky = Hex("#162038");
        public static readonly Color DawnWarm = Hex("#F4A261");
        public static readonly Color FogMist = Hex("#C8CDD4");

        public static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return Color.magenta;
        }

        public static Material MakeLitMaterial(string name, Color color, float smoothness = 0.25f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError($"[NH44] Missing shader 'Universal Render Pipeline/Lit' for material '{name}'.");
                return null;
            }
            var mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            else
                mat.color = color;
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        public static Color ActivityColor(uint activity)
        {
            switch (activity)
            {
                case 1: // Commuting to work
                case 4: // Commuting home
                    return AccentOchre;
                case 2: // Working
                    return WorkBlue;
                case 3: // Lunch
                case 6: // Shopping
                    return MarketTerracotta;
                case 5: // Gym / leisure
                    return LeisureGreen;
                default:
                    return RestSlate;
            }
        }
    }
}
