using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NH44
{
    /// <summary>
    /// Lightweight, Intel UHD-friendly URP monsoon-dusk visual showcase layer:
    ///   - Film-finish URP Volume (ACES, Bloom, SplitToning warm/cool grading,
    ///     FilmGrain, Vignette, anomaly-scaled ChromaticAberration, speed MotionBlur)
    ///   - Camera SMAA anti-aliasing
    ///   - Soft rising chai kettle steam particles
    ///   - Additive warm lamp mist shafts near hero hubs
    ///   - Height-driven wet road puddle accents & subtle contact shadow grounding
    ///   - Dynamic anomaly proximity chromatic aberration / vignette pulse
    /// </summary>
    public sealed class Nh44AtmosphereShowcase : MonoBehaviour
    {
        private Volume _volume;
        private VolumeProfile _profile;
        private ChromaticAberration _chromatic;
        private MotionBlur _motionBlur;
        private Vignette _vignette;
        private Transform _anomalyTarget;
        private readonly List<Object> _owned = new List<Object>();

        public void Initialize(
            Camera mainCam,
            Vector3 chaiCartPos,
            Vector3 hearthPos,
            Transform anomalyTarget,
            float districtCenterZ)
        {
            _anomalyTarget = anomalyTarget;

            ConfigureCameraAntiAliasing(mainCam);
            BuildFilmFinishVolume();
            SpawnChaiSteam(chaiCartPos + new Vector3(-0.32f, 1.48f, -0.02f));
            SpawnLampMistCones(chaiCartPos, hearthPos, districtCenterZ);
            SpawnWetRoadPuddles(districtCenterZ);
            SpawnContactShadow(chaiCartPos + new Vector3(0f, 0.21f, 0f), new Vector2(2.6f, 1.6f));
        }

        private void OnDestroy()
        {
            if (_profile != null) Destroy(_profile);
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null) Destroy(_owned[i]);
            }
            _owned.Clear();
        }

        private static void ConfigureCameraAntiAliasing(Camera cam)
        {
            if (cam == null) return;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null)
            {
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.Medium;
                data.renderPostProcessing = true;
            }
        }

        private void BuildFilmFinishVolume()
        {
            var volGo = new GameObject("NH44_FilmFinish_Volume");
            volGo.transform.SetParent(transform, false);
            _volume = volGo.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 20f;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _volume.profile = _profile;

            var tone = _profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = _profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.42f);
            bloom.scatter.Override(0.68f);

            var color = _profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.10f);
            color.contrast.Override(14f);
            color.saturation.Override(8f);

            // Warm amber highlights vs cool monsoon slate shadows
            var split = _profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.42f, 0.50f, 0.62f));
            split.highlights.Override(new Color(1.00f, 0.86f, 0.68f));
            split.balance.Override(-8f);

            _vignette = _profile.Add<Vignette>(true);
            _vignette.intensity.Override(0.24f);
            _vignette.smoothness.Override(0.48f);

            var grain = _profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.16f);
            grain.response.Override(0.65f);

            _chromatic = _profile.Add<ChromaticAberration>(true);
            _chromatic.intensity.Override(0.02f);

            _motionBlur = _profile.Add<MotionBlur>(true);
            _motionBlur.intensity.Override(0.0f);
        }

        private void SpawnChaiSteam(Vector3 origin)
        {
            var go = new GameObject("VFX_ChaiSteam");
            go.transform.SetParent(transform, false);
            go.transform.position = origin;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.32f, 0.58f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            main.startColor = new Color(0.95f, 0.92f, 0.86f, 0.24f);
            main.maxParticles = 32;
            main.gravityModifier = -0.06f;

            var emit = ps.emission;
            emit.rateOverTime = 11f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.08f;

            var sizeOver = ps.sizeOverLifetime;
            sizeOver.enabled = true;
            sizeOver.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.55f, 1.0f),
                new Keyframe(1f, 1.55f)));

            var colorOver = ps.colorOverLifetime;
            colorOver.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.92f, 0.90f, 0.86f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.25f), new GradientAlphaKey(0f, 1f) });
            colorOver.color = grad;

            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = MakeSoftParticleMaterial(new Color(0.96f, 0.94f, 0.90f, 0.28f));
        }

        private void SpawnLampMistCones(Vector3 chaiCartPos, Vector3 hearthPos, float cz)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return;

            var coneMat = new Material(unlit);
            coneMat.SetFloat("_Surface", 1f);
            coneMat.SetFloat("_Blend", 2f); // Additive
            coneMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            coneMat.SetInt("_DstBlend", (int)BlendMode.One);
            coneMat.SetInt("_ZWrite", 0);
            coneMat.renderQueue = (int)RenderQueue.Transparent + 10;
            coneMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            Texture2D gradTex = BuildSoftConeTexture();
            coneMat.SetTexture("_BaseMap", gradTex);
            coneMat.SetColor("_BaseColor", new Color(1.0f, 0.78f, 0.44f, 0.14f));
            _owned.Add(coneMat);

            Vector3[] spots =
            {
                chaiCartPos + new Vector3(0.4f, 2.2f, 0f),
                hearthPos + new Vector3(6.2f, 3.0f, 0f),
                new Vector3(-20.2f, 3.4f, cz - 28f),
                new Vector3(-20.2f, 3.4f, cz - 2f),
                new Vector3(0f, 3.5f, cz - 18f),
                new Vector3(0f, 3.5f, cz + 8f)
            };

            for (int i = 0; i < spots.Length; i++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                c.name = $"LampMistCone_{i}";
                c.transform.SetParent(transform, false);
                c.transform.position = spots[i];
                c.transform.localScale = new Vector3(4.2f, 3.0f, 4.2f);
                Destroy(c.GetComponent<Collider>());
                c.GetComponent<Renderer>().sharedMaterial = coneMat;
            }
        }

        private void SpawnWetRoadPuddles(float cz)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return;

            var puddleMat = new Material(lit) { name = "M_WetPuddle" };
            puddleMat.SetColor("_BaseColor", new Color(0.06f, 0.08f, 0.10f, 0.62f));
            puddleMat.SetFloat("_Surface", 1f);
            puddleMat.SetFloat("_Smoothness", 0.96f);
            puddleMat.SetFloat("_Metallic", 0.18f);
            puddleMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            puddleMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            puddleMat.SetInt("_ZWrite", 0);
            puddleMat.renderQueue = (int)RenderQueue.Transparent - 5;
            puddleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            Texture2D maskTex = BuildSoftCircleTexture(64, 1.0f);
            puddleMat.SetTexture("_BaseMap", maskTex);
            _owned.Add(puddleMat);

            (Vector3 pos, Vector2 size)[] puddles =
            {
                (new Vector3(-14.8f, 0.092f, cz - 36f), new Vector2(4.2f, 8.6f)),
                (new Vector3(-15.9f, 0.092f, cz - 14f), new Vector2(3.6f, 6.4f)),
                (new Vector3(-4.2f, 0.108f, cz - 26f), new Vector2(4.8f, 11.2f)),
                (new Vector3(4.6f, 0.108f, cz - 6f), new Vector2(5.2f, 9.8f)),
                (new Vector3(-24.8f, 0.046f, cz - 26f), new Vector2(6.5f, 5.2f))
            };

            for (int i = 0; i < puddles.Length; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Quad);
                p.name = $"WetPuddle_{i}";
                p.transform.SetParent(transform, false);
                p.transform.position = puddles[i].pos;
                p.transform.rotation = Quaternion.Euler(90f, (i * 23) % 45, 0f);
                p.transform.localScale = new Vector3(puddles[i].size.x, puddles[i].size.y, 1f);
                Destroy(p.GetComponent<Collider>());
                p.GetComponent<Renderer>().sharedMaterial = puddleMat;
            }
        }

        private void SpawnContactShadow(Vector3 pos, Vector2 size)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return;
            var mat = new Material(unlit);
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)RenderQueue.Transparent - 10;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetTexture("_BaseMap", BuildSoftCircleTexture(64, 0.58f));
            mat.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0.52f));
            _owned.Add(mat);

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "ContactShadow_HeroCart";
            q.transform.SetParent(transform, false);
            q.transform.position = pos;
            q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            Destroy(q.GetComponent<Collider>());
            q.GetComponent<Renderer>().sharedMaterial = mat;
        }

        public void TickDynamicEffects(Vector3 viewerPos, float vehicleSpeedMps)
        {
            if (_motionBlur != null)
            {
                float speed01 = Mathf.Clamp01(vehicleSpeedMps / 24f);
                _motionBlur.intensity.Override(speed01 * 0.28f);
            }

            if (_anomalyTarget != null && _chromatic != null && _vignette != null)
            {
                float d = Vector3.Distance(viewerPos, _anomalyTarget.position);
                float near01 = Mathf.Clamp01(1f - (d - 6f) / 36f);
                _chromatic.intensity.Override(Mathf.Lerp(0.02f, 0.32f, near01));
                _vignette.intensity.Override(Mathf.Lerp(0.24f, 0.38f, near01));
            }
        }

        private Material MakeSoftParticleMaterial(Color tint)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = new Material(unlit);
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetTexture("_BaseMap", BuildSoftCircleTexture(64, 1.0f));
            mat.SetColor("_BaseColor", tint);
            _owned.Add(mat);
            return mat;
        }

        private Texture2D BuildSoftCircleTexture(int size, float alphaScale)
        {
            var tex = new Texture2D(size, size, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - r) / r;
                    float dy = (y + 0.5f - r) / r;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * alphaScale;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            _owned.Add(tex);
            return tex;
        }

        private Texture2D BuildSoftConeTexture()
        {
            const int w = 32;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1); // 0 bottom, 1 top (lamp head)
                float verticalFade = Mathf.SmoothStep(0f, 1f, v) * (1f - Mathf.Pow(v, 5f) * 0.2f);
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((x / (float)(w - 1)) * 2f - 1f);
                    float edge = Mathf.Clamp01(1f - u);
                    float a = verticalFade * edge * edge;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            _owned.Add(tex);
            return tex;
        }
    }
}
