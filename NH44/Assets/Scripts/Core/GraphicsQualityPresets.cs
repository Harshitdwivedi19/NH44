using UnityEngine;

namespace NH44.Core
{
    public enum GraphicsPresetTier
    {
        Low = 0,
        Medium = 1,
        High = 2,
        Ultra = 3,
        Cinematic = 4
    }

    public struct GraphicsPresetSettings
    {
        public GraphicsPresetTier Tier;
        public float ShadowDistance;
        public int TargetFrameRate;
        public float FogDensityMultiplier;
        public float LodBias;
        public int TextureMipLimit;
        public bool EnableSoftShadows;
    }

    /// <summary>
    /// Hardware-scalable graphics preset definitions (Low → Cinematic) adjusting
    /// real rendering costs independently of simulation quality.
    /// </summary>
    public static class GraphicsQualityPresets
    {
        public static GraphicsPresetSettings Get(GraphicsPresetTier tier)
        {
            switch (tier)
            {
                case GraphicsPresetTier.Low:
                    return new GraphicsPresetSettings
                    {
                        Tier = tier,
                        ShadowDistance = 35f,
                        TargetFrameRate = 30,
                        FogDensityMultiplier = 1.25f,
                        LodBias = 0.6f,
                        TextureMipLimit = 1,
                        EnableSoftShadows = false
                    };
                case GraphicsPresetTier.Medium:
                    return new GraphicsPresetSettings
                    {
                        Tier = tier,
                        ShadowDistance = 65f,
                        TargetFrameRate = 60,
                        FogDensityMultiplier = 1.1f,
                        LodBias = 0.85f,
                        TextureMipLimit = 0,
                        EnableSoftShadows = true
                    };
                case GraphicsPresetTier.Ultra:
                    return new GraphicsPresetSettings
                    {
                        Tier = tier,
                        ShadowDistance = 160f,
                        TargetFrameRate = 60,
                        FogDensityMultiplier = 0.9f,
                        LodBias = 1.5f,
                        TextureMipLimit = 0,
                        EnableSoftShadows = true
                    };
                case GraphicsPresetTier.Cinematic:
                    return new GraphicsPresetSettings
                    {
                        Tier = tier,
                        ShadowDistance = 240f,
                        TargetFrameRate = 60,
                        FogDensityMultiplier = 0.85f,
                        LodBias = 2.0f,
                        TextureMipLimit = 0,
                        EnableSoftShadows = true
                    };
                default: // High
                    return new GraphicsPresetSettings
                    {
                        Tier = GraphicsPresetTier.High,
                        ShadowDistance = 110f,
                        TargetFrameRate = 60,
                        FogDensityMultiplier = 1.0f,
                        LodBias = 1.15f,
                        TextureMipLimit = 0,
                        EnableSoftShadows = true
                    };
            }
        }

        public static void Apply(GraphicsPresetTier tier)
        {
            GraphicsPresetSettings s = Get(tier);
            QualitySettings.shadowDistance = s.ShadowDistance;
            QualitySettings.lodBias = s.LodBias;
            QualitySettings.globalTextureMipmapLimit = s.TextureMipLimit;
            Application.targetFrameRate = s.TargetFrameRate;
            Nh44Logger.Info("Rendering", $"Applied preset {tier} (shadowDist={s.ShadowDistance}m, lodBias={s.LodBias})");
        }
    }
}
