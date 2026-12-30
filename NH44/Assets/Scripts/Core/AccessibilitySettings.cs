using System;
using UnityEngine;

namespace NH44.Core
{
    /// <summary>
    /// Persistent accessibility & comfort preferences (subtitles, FOV, camera shake,
    /// motion-sickness reduction, and sensitivity) decoupled from UI layout.
    /// </summary>
    [Serializable]
    public sealed class AccessibilitySettings
    {
        public bool SubtitlesEnabled = true;
        public float SubtitleScale = 1.0f;       // 0.75..1.5
        public float SubtitleBgOpacity01 = 0.75f;
        public float FieldOfViewDeg = 60.0f;     // 50..95
        public float CameraShakeScale01 = 1.0f;  // 0..1
        public bool ReduceMotionEffects;
        public float LookSensitivity = 1.0f;     // 0.25..3.0

        public void Clamp()
        {
            SubtitleScale = Mathf.Clamp(SubtitleScale, 0.75f, 1.5f);
            SubtitleBgOpacity01 = Mathf.Clamp01(SubtitleBgOpacity01);
            FieldOfViewDeg = Mathf.Clamp(FieldOfViewDeg, 50f, 95f);
            CameraShakeScale01 = ReduceMotionEffects ? 0f : Mathf.Clamp01(CameraShakeScale01);
            LookSensitivity = Mathf.Clamp(LookSensitivity, 0.25f, 3.0f);
        }
    }
}
