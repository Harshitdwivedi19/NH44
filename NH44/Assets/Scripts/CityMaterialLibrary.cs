using System.Collections.Generic;
using UnityEngine;

namespace NH44
{
    /// <summary>
    /// Procedural PBR texture & tangent-space normal map library built with FastNoiseLite.
    /// Eliminates flat "untextured box" surfaces on roads, sidewalks, plazas, and facades
    /// while staying lightweight for integrated GPUs.
    /// </summary>
    public sealed class CityMaterialLibrary
    {
        private readonly List<Object> _owned = new List<Object>();
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public Material UrbanAsphalt { get; private set; }
        public Material CityRoad { get; private set; }
        public Material SidewalkPavers { get; private set; }
        public Material BazaarTiles { get; private set; }
        public Material ConcreteTrim { get; private set; }
        public Material DarkMetal { get; private set; }
        public Material Bark { get; private set; }
        public Material FoliageA { get; private set; }
        public Material FoliageB { get; private set; }
        public Material FoliageDark { get; private set; }
        public Material WindowLit { get; private set; }
        public Material WindowDark { get; private set; }
        public Material StorefrontRecess { get; private set; }
        public Material ReservoirWater { get; private set; }
        public Material[] FacadeWalls { get; private set; }
        public Material[] Awnings { get; private set; }

        public CityMaterialLibrary()
        {
            UrbanAsphalt = BuildPbrNoiseMat("M_UrbanAsphalt", new Color(0.24f, 0.24f, 0.23f), new Color(0.31f, 0.30f, 0.28f), 256, 0.14f, 0.0f, 0.45f, 18f, 101);
            CityRoad = BuildPbrNoiseMat("M_CityAsphalt", new Color(0.13f, 0.14f, 0.16f), new Color(0.20f, 0.21f, 0.23f), 256, 0.26f, 0.05f, 0.55f, 10f, 202);
            SidewalkPavers = BuildTileMat("M_SidewalkPavers", new Color(0.56f, 0.54f, 0.49f), new Color(0.39f, 0.37f, 0.33f), 256, 4, 4, 0.14f, 0.72f, 24f, 303);
            BazaarTiles = BuildTileMat("M_BazaarTiles", new Color(0.67f, 0.56f, 0.44f), new Color(0.45f, 0.36f, 0.29f), 256, 6, 6, 0.18f, 0.78f, 10f, 404);
            ConcreteTrim = BuildPbrNoiseMat("M_ConcreteTrim", new Color(0.56f, 0.54f, 0.50f), new Color(0.66f, 0.64f, 0.59f), 128, 0.12f, 0.0f, 0.42f, 6f, 505);
            DarkMetal = BuildPbrNoiseMat("M_DarkMetal", new Color(0.16f, 0.18f, 0.20f), new Color(0.24f, 0.26f, 0.29f), 128, 0.48f, 0.78f, 0.25f, 4f, 606);
            Bark = BuildBarkMat("M_Bark", new Color(0.28f, 0.20f, 0.14f), new Color(0.16f, 0.11f, 0.08f));
            FoliageA = BuildPbrNoiseMat("M_FoliageNeem", new Color(0.19f, 0.30f, 0.14f), new Color(0.30f, 0.43f, 0.21f), 128, 0.16f, 0.0f, 0.65f, 2f, 707);
            FoliageB = BuildPbrNoiseMat("M_FoliageEuc", new Color(0.22f, 0.33f, 0.20f), new Color(0.34f, 0.46f, 0.29f), 128, 0.16f, 0.0f, 0.65f, 2f, 808);
            FoliageDark = BuildPbrNoiseMat("M_FoliageShade", new Color(0.13f, 0.22f, 0.11f), new Color(0.20f, 0.31f, 0.16f), 128, 0.10f, 0.0f, 0.55f, 2f, 909);
            StorefrontRecess = BuildPbrNoiseMat("M_StoreRecess", new Color(0.12f, 0.13f, 0.15f), new Color(0.20f, 0.19f, 0.18f), 128, 0.35f, 0.15f, 0.30f, 3f, 1111);
            ReservoirWater = BuildPbrNoiseMat("M_ReservoirWater", new Color(0.08f, 0.26f, 0.38f), new Color(0.14f, 0.38f, 0.48f), 256, 0.92f, 0.12f, 0.35f, 6f, 1212);

            WindowLit = BuildWindowMat("M_WindowLit", true);
            WindowDark = BuildWindowMat("M_WindowDark", false);

            FacadeWalls = new[]
            {
                BuildStuccoMat("M_WallSandstone", new Color(0.68f, 0.50f, 0.37f), new Color(0.56f, 0.40f, 0.29f), 1301),
                BuildStuccoMat("M_WallLimestone", new Color(0.74f, 0.70f, 0.63f), new Color(0.62f, 0.58f, 0.51f), 1302),
                BuildStuccoMat("M_WallSage", new Color(0.42f, 0.49f, 0.43f), new Color(0.33f, 0.39f, 0.34f), 1303),
                BuildBrickMat("M_WallTerracotta", new Color(0.58f, 0.31f, 0.22f), new Color(0.44f, 0.24f, 0.17f), 1304),
                BuildStuccoMat("M_WallSlate", new Color(0.52f, 0.54f, 0.56f), new Color(0.42f, 0.44f, 0.47f), 1305)
            };

            Awnings = new[]
            {
                BuildAwningMat("M_AwningOchre", new Color(0.78f, 0.43f, 0.12f), new Color(0.92f, 0.85f, 0.72f)),
                BuildAwningMat("M_AwningTeal", new Color(0.11f, 0.42f, 0.40f), new Color(0.86f, 0.88f, 0.84f)),
                BuildAwningMat("M_AwningBrick", new Color(0.64f, 0.22f, 0.17f), new Color(0.90f, 0.82f, 0.70f)),
                BuildAwningMat("M_AwningBlue", new Color(0.18f, 0.34f, 0.52f), new Color(0.86f, 0.88f, 0.92f))
            };
        }

        public void Dispose()
        {
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null) Object.Destroy(_owned[i]);
            }
            _owned.Clear();
        }

        private Material CreateUrpLit(string name, Texture2D albedo, Texture2D normal, float smoothness, float metallic, float bumpScale, Vector2 tiling)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(s) { name = name };
            if (albedo != null)
            {
                m.SetTexture(BaseMapId, albedo);
                m.SetTextureScale(BaseMapId, tiling);
                m.SetColor(BaseColorId, Color.white);
            }
            if (normal != null)
            {
                m.SetTexture(BumpMapId, normal);
                m.SetTextureScale(BumpMapId, tiling);
                m.SetFloat(BumpScaleId, bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat(SmoothnessId, smoothness);
            m.SetFloat(MetallicId, metallic);
            _owned.Add(m);
            return m;
        }

        private Material BuildPbrNoiseMat(string name, Color a, Color b, int res, float smoothness, float metallic, float bumpScale, float tiling, int seed)
        {
            var n = MakeNoise(seed, 0.08f, 4);
            var h = new float[res * res];
            var albedo = NewTex(name + "_Albedo", res, res, false);
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float v = Mathf.Clamp01(n.GetNoise(x, y) * 0.5f + 0.5f);
                    float fine = Mathf.Clamp01(n.GetNoise(x * 3.1f + 41f, y * 3.1f + 17f) * 0.5f + 0.5f);
                    float mix = v * 0.72f + fine * 0.28f;
                    h[y * res + x] = mix;
                    albedo.SetPixel(x, y, Color.Lerp(a, b, mix));
                }
            }
            albedo.Apply(true);
            var normal = BuildNormalMap(name + "_Normal", h, res, res, 2.2f);
            return CreateUrpLit(name, albedo, normal, smoothness, metallic, bumpScale, new Vector2(tiling, tiling));
        }

        private Material BuildTileMat(string name, Color tileCol, Color groutCol, int res, int cols, int rows, float smoothness, float bumpScale, float tiling, int seed)
        {
            var n = MakeNoise(seed, 0.07f, 3);
            var h = new float[res * res];
            var albedo = NewTex(name + "_Albedo", res, res, false);
            float cw = res / (float)cols;
            float ch = res / (float)rows;

            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    int cx = Mathf.FloorToInt(x / cw);
                    int cy = Mathf.FloorToInt(y / ch);
                    float fx = (x % cw) / cw;
                    float fy = (y % ch) / ch;
                    bool grout = fx < 0.045f || fx > 0.955f || fy < 0.045f || fy > 0.955f;
                    float grain = n.GetNoise(x * 1.4f, y * 1.4f) * 0.08f;
                    float cellShade = (((cx * 37 + cy * 73) & 7) / 7f - 0.5f) * 0.09f;
                    if (grout)
                    {
                        h[y * res + x] = 0.15f;
                        albedo.SetPixel(x, y, groutCol);
                    }
                    else
                    {
                        float hv = Mathf.Clamp01(0.82f + grain);
                        h[y * res + x] = hv;
                        Color c = tileCol * (1f + grain + cellShade);
                        albedo.SetPixel(x, y, new Color(c.r, c.g, c.b, 1f));
                    }
                }
            }
            albedo.Apply(true);
            var normal = BuildNormalMap(name + "_Normal", h, res, res, 3.0f);
            return CreateUrpLit(name, albedo, normal, smoothness, 0.0f, bumpScale, new Vector2(tiling, tiling));
        }

        private Material BuildStuccoMat(string name, Color baseCol, Color shadeCol, int seed)
        {
            const int res = 128;
            var n = MakeNoise(seed, 0.09f, 4);
            var h = new float[res * res];
            var albedo = NewTex(name + "_Albedo", res, res, false);
            for (int y = 0; y < res; y++)
            {
                // Subtle bottom grime gradient for grounded architecture
                float vGrad = Mathf.Clamp01(y / (float)(res * 0.35f));
                for (int x = 0; x < res; x++)
                {
                    float v = Mathf.Clamp01(n.GetNoise(x, y) * 0.5f + 0.5f);
                    h[y * res + x] = v;
                    Color c = Color.Lerp(shadeCol, baseCol, v * 0.6f + vGrad * 0.4f);
                    albedo.SetPixel(x, y, c);
                }
            }
            albedo.Apply(true);
            var normal = BuildNormalMap(name + "_Normal", h, res, res, 1.8f);
            return CreateUrpLit(name, albedo, normal, 0.10f, 0.0f, 0.48f, new Vector2(2f, 2f));
        }

        private Material BuildBrickMat(string name, Color brickCol, Color mortarCol, int seed)
        {
            const int res = 128;
            var n = MakeNoise(seed, 0.12f, 3);
            var h = new float[res * res];
            var albedo = NewTex(name + "_Albedo", res, res, false);
            const int rows = 8;
            const int cols = 4;
            for (int y = 0; y < res; y++)
            {
                int row = (y * rows) / res;
                float ry = (y * rows / (float)res) - row;
                float shift = (row % 2) * 0.5f;
                for (int x = 0; x < res; x++)
                {
                    float sx = (x * cols / (float)res) + shift;
                    int col = Mathf.FloorToInt(sx);
                    float rx = sx - col;
                    bool mortar = rx < 0.06f || rx > 0.94f || ry < 0.10f || ry > 0.90f;
                    float g = n.GetNoise(x, y) * 0.10f;
                    if (mortar)
                    {
                        h[y * res + x] = 0.2f;
                        albedo.SetPixel(x, y, mortarCol * 0.92f);
                    }
                    else
                    {
                        float tint = (((row * 19 + col * 41) & 7) / 7f - 0.5f) * 0.14f;
                        h[y * res + x] = 0.85f + g;
                        albedo.SetPixel(x, y, brickCol * (1f + tint + g));
                    }
                }
            }
            albedo.Apply(true);
            var normal = BuildNormalMap(name + "_Normal", h, res, res, 3.0f);
            return CreateUrpLit(name, albedo, normal, 0.10f, 0.0f, 0.65f, new Vector2(3f, 3f));
        }

        private Material BuildBarkMat(string name, Color a, Color b)
        {
            const int res = 128;
            var n = MakeNoise(777, 0.16f, 4);
            var h = new float[res * res];
            var albedo = NewTex(name + "_Albedo", res, res, false);
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float v = Mathf.Clamp01(n.GetNoise(x * 2.2f, y * 0.45f) * 0.5f + 0.5f);
                    h[y * res + x] = v;
                    albedo.SetPixel(x, y, Color.Lerp(b, a, v));
                }
            }
            albedo.Apply(true);
            var normal = BuildNormalMap(name + "_Normal", h, res, res, 3.0f);
            return CreateUrpLit(name, albedo, normal, 0.06f, 0.0f, 0.72f, new Vector2(1.5f, 3f));
        }

        private Material BuildAwningMat(string name, Color mainCol, Color stripeCol)
        {
            const int res = 64;
            var albedo = NewTex(name + "_Albedo", res, res, false);
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    bool stripe = ((x / 8) % 2) == 0;
                    albedo.SetPixel(x, y, stripe ? mainCol : stripeCol);
                }
            }
            albedo.Apply(true);
            return CreateUrpLit(name, albedo, null, 0.18f, 0.0f, 0f, Vector2.one);
        }

        private Material BuildWindowMat(string name, bool lit)
        {
            const int res = 64;
            var albedo = NewTex(name + "_Albedo", res, res, false);
            Color frame = new Color(0.14f, 0.14f, 0.15f);
            Color pane = lit ? new Color(0.95f, 0.76f, 0.45f) : new Color(0.12f, 0.17f, 0.23f);
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    bool mullion = x < 4 || x > res - 5 || y < 4 || y > res - 5 || Mathf.Abs(x - res / 2) < 2 || Mathf.Abs(y - res / 2) < 2;
                    float grad = 0.78f + 0.22f * (y / (float)res);
                    albedo.SetPixel(x, y, mullion ? frame : pane * grad);
                }
            }
            albedo.Apply(true);
            var m = CreateUrpLit(name, albedo, null, lit ? 0.55f : 0.85f, lit ? 0.05f : 0.25f, 0f, Vector2.one);
            if (lit)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor(EmissionColorId, new Color(0.98f, 0.68f, 0.30f) * 0.85f);
                m.SetTexture("_EmissionMap", albedo);
            }
            return m;
        }

        private Texture2D BuildNormalMap(string name, float[] height, int w, int h, float strength)
        {
            var tex = NewTex(name, w, h, true);
            for (int y = 0; y < h; y++)
            {
                int ym = (y - 1 + h) % h;
                int yp = (y + 1) % h;
                for (int x = 0; x < w; x++)
                {
                    int xm = (x - 1 + w) % w;
                    int xp = (x + 1) % w;
                    float dx = (height[y * w + xp] - height[y * w + xm]) * strength;
                    float dy = (height[yp * w + x] - height[ym * w + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    tex.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
                }
            }
            tex.Apply(true);
            return tex;
        }

        private Texture2D NewTex(string name, int w, int h, bool linear)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };
            _owned.Add(t);
            return t;
        }

        private static FastNoiseLite MakeNoise(int seed, float freq, int octaves)
        {
            var fn = new FastNoiseLite(seed);
            fn.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            fn.SetFractalType(FastNoiseLite.FractalType.FBm);
            fn.SetFractalOctaves(octaves);
            fn.SetFrequency(freq);
            return fn;
        }
    }
}
