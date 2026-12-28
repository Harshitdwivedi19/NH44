using UnityEngine;

namespace NH44
{
    /// <summary>
    /// Single source of truth for NH44 realistic North Indian daylight palette,
    /// procedural PBR textures, and URP Lit materials (zero external assets required).
    /// </summary>
    public static class Palette
    {
        // Muted, grounded North Indian corridor palette (eliminates toy-block look)
        public static readonly Color Tarmac = Hex("#1F242B");
        public static readonly Color AsphaltShoulder = Hex("#4B4740");
        public static readonly Color Concrete = Hex("#8E8C84");
        public static readonly Color ConcreteLight = Hex("#B8B2A6");
        public static readonly Color FieldMustard = Hex("#7A7F3C");
        public static readonly Color Sandstone = Hex("#B88462");
        public static readonly Color Limestone = Hex("#C8BEB0");
        public static readonly Color SagePlaster = Hex("#6E7F70");
        public static readonly Color BrickTerracotta = Hex("#9E543D");
        public static readonly Color HighwayGreen = Hex("#1B5A3E");
        public static readonly Color ShadowSlate = Hex("#3A4756");
        public static readonly Color AccentOchre = Hex("#D97706");
        public static readonly Color WorkBlue = Hex("#3882B8");
        public static readonly Color LeisureGreen = Hex("#3B8C5E");
        public static readonly Color MarketTerracotta = Hex("#B85032");
        public static readonly Color RestSlate = Hex("#5C6878");
        public static readonly Color ArjunGold = Hex("#F2C94C");

        // Atmospheric & lighting colors
        public static readonly Color SunWarm = Hex("#FFE6BE");
        public static readonly Color SkyCool = Hex("#7DAAD6");
        public static readonly Color EquatorWarm = Hex("#D5C7B0");
        public static readonly Color GroundBounce = Hex("#444032");
        public static readonly Color AnomalyViolet = Hex("#7C3AED");
        public static readonly Color AnomalyGlow = Hex("#A855F7");
        public static readonly Color ItGlassBlue = Hex("#34506E");
        public static readonly Color TollSilver = Hex("#C5CCD4");
        public static readonly Color DhabaAmber = Hex("#C87A2B");
        public static readonly Color NightSky = Hex("#10192E");
        public static readonly Color NightSun = Hex("#6478A8");
        public static readonly Color DawnWarm = Hex("#F09C5C");
        public static readonly Color FogMist = Hex("#C9CFD6");
        public static readonly Color HorizonHaze = Hex("#B8C8D8");
        public static readonly Color FoothillSlate = Hex("#5D6E68");
        public static readonly Color BarkBrown = Hex("#4C3A2C");
        public static readonly Color FoliageNeem = Hex("#3E5B32");
        public static readonly Color FoliageEucalyptus = Hex("#4C6B46");

        // Sleek translucent frosted-dark cinematic HUD colors
        public static readonly Color HudBg = new Color(0.043f, 0.059f, 0.078f, 0.80f);
        public static readonly Color HudRaised = new Color(0.095f, 0.125f, 0.165f, 0.88f);
        public static readonly Color HudBorder = new Color(0.24f, 0.31f, 0.40f, 0.55f);
        public static readonly Color HudActive = new Color(0.851f, 0.467f, 0.024f, 0.92f);
        public static readonly Color HudText = Hex("#F1F5F9");
        public static readonly Color HudMuted = Hex("#94A3B8");
        public static readonly Color HudCyan = Hex("#7DD3FC");

        public static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return Color.magenta;
        }

        public static Material MakeLitMaterial(string name, Color color, float smoothness = 0.2f, float metallic = 0.0f)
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
            if (mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", metallic);
            return mat;
        }

        public static Material MakeEmissiveMaterial(string name, Color baseColor, Color emissionColor, float emissionIntensity = 2.0f, float smoothness = 0.4f)
        {
            var mat = MakeLitMaterial(name, baseColor, smoothness);
            if (mat == null) return null;
            SetEmission(mat, emissionColor * emissionIntensity);
            return mat;
        }

        public static void SetEmission(Material mat, Color hdrColor)
        {
            if (mat == null) return;
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", hdrColor);
        }

        public static Material MakeFarmlandMaterial(float tileX = 14f, float tileZ = 24f)
        {
            const int size = 512;
            var tex = CreateTex("T_Farmland", size, size, TextureWrapMode.Repeat);
            var cols = new Color32[size * size];

            Color[] cropPalette =
            {
                Hex("#5D6B36"), // deep wheat green
                Hex("#78803A"), // olive crop
                Hex("#A09644"), // ripening mustard
                Hex("#8A7448"), // dry fallow ochre
                Hex("#4C5E2D"), // irrigated paddy/sugarcane
                Hex("#6B6042"), // tilled loam soil
            };

            // Partition into realistic irregular Haryana agricultural field plots (8x8 grid with jittered strips)
            const int grid = 8;
            int cell = size / grid;
            var plotColor = new Color[grid * grid];
            var plotAngle = new int[grid * grid];
            for (int gy = 0; gy < grid; gy++)
            {
                for (int gx = 0; gx < grid; gx++)
                {
                    uint h = Hash(gx * 73 + 17, gy * 131 + 29);
                    plotColor[gy * grid + gx] = cropPalette[h % (uint)cropPalette.Length];
                    plotAngle[gy * grid + gx] = (int)(h & 1);
                }
            }

            Color bundColor = Hex("#6C5C42");
            Color canalColor = Hex("#3A5A62");
            for (int y = 0; y < size; y++)
            {
                int gy = y / cell;
                int ly = y % cell;
                for (int x = 0; x < size; x++)
                {
                    int gx = x / cell;
                    int lx = x % cell;
                    float n = ValueNoise(x * 0.08f, y * 0.08f) * 0.14f - 0.07f;
                    float micro = (Hash(x, y) & 255) / 255.0f * 0.05f - 0.025f;

                    Color c = plotColor[gy * grid + gx];
                    // Plowing furrow stripes
                    int furrowCoord = plotAngle[gy * grid + gx] == 0 ? lx : ly;
                    float furrow = ((furrowCoord % 6) < 2) ? -0.045f : 0.015f;

                    c.r = Mathf.Clamp01(c.r + n + micro + furrow);
                    c.g = Mathf.Clamp01(c.g + n + micro + furrow);
                    c.b = Mathf.Clamp01(c.b + n * 0.7f + micro + furrow * 0.5f);

                    // Field bund (dirt border)
                    if (lx <= 1 || ly <= 1 || lx >= cell - 1 || ly >= cell - 1)
                    {
                        c = Color.Lerp(c, bundColor, 0.72f);
                    }
                    // Subtle irrigation canal running through tile
                    if (y >= 252 && y <= 258)
                    {
                        c = Color.Lerp(c, canalColor, 0.65f);
                    }
                    cols[y * size + x] = c;
                }
            }

            tex.SetPixels32(cols);
            tex.Apply(true, true);

            var mat = MakeLitMaterial("M_FarmlandPBR", Color.white, 0.08f);
            if (mat != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.mainTextureScale = new Vector2(tileX, tileZ);
            }
            return mat;
        }

        public static Material MakeHighwayMaterial(string name, float tileV, bool isSpine)
        {
            const int w = 256;
            const int h = 256;
            var tex = CreateTex(name + "_Tex", w, h, TextureWrapMode.Repeat);
            var cols = new Color32[w * h];

            Color asphalt = Hex("#22262C");
            Color shoulder = Hex("#3A3933");
            Color lineYellow = Hex("#D8A634");
            Color lineWhite = Hex("#E5E8EC");
            Color curb = Hex("#7C7A72");

            for (int y = 0; y < h; y++)
            {
                bool dashOn = (y % 64) < 30;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float grain = ((Hash(x, y) & 255) / 255.0f - 0.5f) * 0.08f;
                    float patch = (ValueNoise(x * 0.05f, y * 0.05f) - 0.5f) * 0.05f;
                    Color c = asphalt;

                    // Outer dirt/paved shoulders
                    if (u < 0.06f || u > 0.94f)
                    {
                        c = shoulder;
                    }
                    else
                    {
                        // Tire wear darkening in lane centers
                        float wear = Mathf.Sin((u - 0.06f) / 0.88f * Mathf.PI * 4f);
                        float d = wear * wear * 0.04f;
                        c = new Color(c.r - d, c.g - d, c.b - d, 1f);
                    }

                    // Yellow edge lines
                    if ((u > 0.07f && u < 0.09f) || (u > 0.91f && u < 0.93f))
                        c = lineYellow;

                    // Center divider / median curb
                    if (isSpine && u > 0.48f && u < 0.52f)
                        c = curb;
                    else if (!isSpine && u > 0.49f && u < 0.51f && dashOn)
                        c = lineYellow;

                    // White dashed lane markings
                    if (dashOn && ((u > 0.27f && u < 0.285f) || (u > 0.715f && u < 0.73f)))
                        c = lineWhite;

                    c.r = Mathf.Clamp01(c.r + grain + patch);
                    c.g = Mathf.Clamp01(c.g + grain + patch);
                    c.b = Mathf.Clamp01(c.b + grain + patch);
                    cols[y * w + x] = c;
                }
            }

            tex.SetPixels32(cols);
            tex.Apply(true, true);

            var mat = MakeLitMaterial(name, Color.white, 0.30f);
            if (mat != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.mainTextureScale = new Vector2(1f, Mathf.Max(1f, tileV));
            }
            return mat;
        }

        public static Material MakeCityGridMaterial()
        {
            const int size = 256;
            var tex = CreateTex("T_CityGrid", size, size, TextureWrapMode.Repeat);
            var cols = new Color32[size * size];

            Color slab = Hex("#7E7A71");
            Color road = Hex("#2B3037");
            Color park = Hex("#4B5F3B");

            for (int y = 0; y < size; y++)
            {
                bool roadY = (y < 20) || (y >= 120 && y < 136);
                for (int x = 0; x < size; x++)
                {
                    bool roadX = (x < 20) || (x >= 120 && x < 136);
                    float n = ((Hash(x, y) & 255) / 255.0f - 0.5f) * 0.06f;
                    Color c = (roadX || roadY) ? road : ((x > 160 && y > 160 && x < 236 && y < 236) ? park : slab);
                    if ((roadX && (x == 10 || x == 128) && (y % 20) < 10) || (roadY && (y == 10 || y == 128) && (x % 20) < 10))
                        c = Hex("#B8BEC4");
                    c.r = Mathf.Clamp01(c.r + n);
                    c.g = Mathf.Clamp01(c.g + n);
                    c.b = Mathf.Clamp01(c.b + n);
                    cols[y * size + x] = c;
                }
            }
            tex.SetPixels32(cols);
            tex.Apply(true, true);

            var mat = MakeLitMaterial("M_CityGrid", Color.white, 0.16f);
            if (mat != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.mainTextureScale = new Vector2(3f, 3f);
            }
            return mat;
        }

        public static Material MakeFacadeMaterial(string name, Color wallColor, bool isGlassTower, out Material matRef)
        {
            const int size = 256;
            var albedo = CreateTex(name + "_Alb", size, size, TextureWrapMode.Repeat);
            var emissive = CreateTex(name + "_Em", size, size, TextureWrapMode.Repeat);
            var aCols = new Color32[size * size];
            var eCols = new Color32[size * size];

            int colsCount = isGlassTower ? 8 : 6;
            int rowsCount = isGlassTower ? 10 : 5;
            int cw = size / colsCount;
            int ch = size / rowsCount;

            Color frameCol = isGlassTower ? Hex("#475A6E") : new Color(wallColor.r * 0.65f, wallColor.g * 0.65f, wallColor.b * 0.65f, 1f);
            Color winDark = isGlassTower ? Hex("#1D334A") : Hex("#25303A");
            Color winSkyRef = isGlassTower ? Hex("#4C789E") : Hex("#384A5C");
            Color warmLight = Hex("#FFD699");
            Color coolLight = Hex("#BBE7FF");

            for (int y = 0; y < size; y++)
            {
                int ry = y / ch;
                int ly = y % ch;
                float floorTint = (ry % 2 == 0) ? 0.0f : -0.025f;
                for (int x = 0; x < size; x++)
                {
                    int rx = x / cw;
                    int lx = x % cw;
                    float noise = ((Hash(x, y) & 255) / 255.0f - 0.5f) * 0.045f;
                    uint wh = Hash(rx * 31 + 7, ry * 97 + 13);

                    bool inWin = isGlassTower
                        ? (lx >= 3 && lx < cw - 3 && ly >= 4 && ly < ch - 3)
                        : (lx >= 7 && lx < cw - 7 && ly >= 10 && ly < ch - 11);

                    Color ac;
                    Color ec = Color.black;

                    if (inWin)
                    {
                        float grad = (ly / (float)ch);
                        ac = Color.Lerp(winDark, winSkyRef, grad * 0.65f);
                        bool isLit = (wh % 5) < 2;
                        if (isLit)
                        {
                            ec = isGlassTower ? ((wh & 1) == 0 ? coolLight : warmLight) : warmLight;
                            ec *= isGlassTower ? 0.65f : 0.85f;
                        }
                    }
                    else
                    {
                        // Plinth band at ground floor, cornice lines between floors
                        bool cornice = ly < 3;
                        ac = isGlassTower ? frameCol : wallColor;
                        if (cornice) ac = frameCol;
                        ac.r = Mathf.Clamp01(ac.r + noise + floorTint);
                        ac.g = Mathf.Clamp01(ac.g + noise + floorTint);
                        ac.b = Mathf.Clamp01(ac.b + noise + floorTint);
                    }

                    aCols[y * size + x] = ac;
                    eCols[y * size + x] = ec;
                }
            }

            albedo.SetPixels32(aCols);
            albedo.Apply(true, true);
            emissive.SetPixels32(eCols);
            emissive.Apply(true, true);

            var mat = MakeLitMaterial(name, Color.white, isGlassTower ? 0.78f : 0.18f, isGlassTower ? 0.35f : 0.0f);
            if (mat != null)
            {
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTexture("_EmissionMap", emissive);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.enableInstancing = true;
            }
            matRef = mat;
            return mat;
        }

        public static Material MakeFoliageMaterial(string name, Color tint)
        {
            const int size = 128;
            var tex = CreateTex(name + "_Tex", size, size, TextureWrapMode.Repeat);
            var cols = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = ValueNoise(x * 0.22f, y * 0.22f) * 0.22f - 0.11f;
                    float g = ((Hash(x, y) & 255) / 255.0f - 0.5f) * 0.10f;
                    cols[y * size + x] = new Color(
                        Mathf.Clamp01(tint.r + d + g),
                        Mathf.Clamp01(tint.g + d * 1.15f + g),
                        Mathf.Clamp01(tint.b + d * 0.7f + g),
                        1f);
                }
            }
            tex.SetPixels32(cols);
            tex.Apply(true, true);

            var mat = MakeLitMaterial(name, Color.white, 0.10f);
            if (mat != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.enableInstancing = true;
            }
            return mat;
        }

        public static Color ActivityColor(uint activity)
        {
            switch (activity)
            {
                case 1: // Commuting to work
                case 4: // Commuting home
                    return Hex("#D4882A");
                case 2: // Working
                    return Hex("#3A7CA5");
                case 3: // Lunch
                case 6: // Shopping
                    return Hex("#B85032");
                case 5: // Gym / leisure
                    return Hex("#3B8C5E");
                default:
                    return Hex("#667382");
            }
        }

        private static Texture2D CreateTex(string name, int w, int h, TextureWrapMode wrap)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = wrap,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            return tex;
        }

        private static uint Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        private static float ValueNoise(float x, float y)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float fx = x - xi;
            float fy = y - yi;
            float u = fx * fx * (3f - 2f * fx);
            float v = fy * fy * (3f - 2f * fy);
            float a = (Hash(xi, yi) & 1023) / 1023f;
            float b = (Hash(xi + 1, yi) & 1023) / 1023f;
            float c = (Hash(xi, yi + 1) & 1023) / 1023f;
            float d = (Hash(xi + 1, yi + 1) & 1023) / 1023f;
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }
    }
}
